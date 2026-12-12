// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// An in-memory installation for the action tests: notes the assistant may see with their done and kept-open facts, the settings and
/// speech rows, a pass that may already run, and an audit. The mediator applies the narrow commands to that state and records every
/// command it receives, so a test sees exactly which writes happened.
/// </summary>
internal sealed class ActionTestWorld : IMediator
{
    internal static readonly DateTimeOffset Start = new(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

    private PendingAssistantActionStore? _store;
    private FakeAssistantActionTransactions? _transactions;

    internal ActionTestWorld()
    {
        Time = new ManualTimeProvider(Start);
        Notes = Substitute.For<IAssistantReadRepository>();
        Notes.FindNoteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Visible.Contains(call.Arg<Guid>()) ? AssistantSkillTestSupport.Note(call.Arg<Guid>()) : null);
        Notes.ListNoteIdsWithFactAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<NoteFact>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var set = call.Arg<NoteFact>() == NoteFact.Done ? Done : KeptOpen;
                return (IReadOnlyList<Guid>)call.Arg<IReadOnlyCollection<Guid>>().Where(id => Visible.Contains(id) && set.Contains(id)).ToList();
            });
        Settings = Substitute.For<IDistillSettingsRepository>();
        Settings.FindAsync(Arg.Any<CancellationToken>()).Returns(_ => SettingRow);
        Settings.SaveDailyTokenBudgetAsync(default, default, default).ReturnsForAnyArgs(call =>
        {
            SettingRow ??= new DistillSetting();
            SettingRow.DailyTokenBudget = call.ArgAt<int>(0);
            return Task.CompletedTask;
        });
        Settings.SaveNoteLanguageAsync(default!, default, default).ReturnsForAnyArgs(call =>
        {
            SettingRow ??= new DistillSetting();
            SettingRow.NoteLanguage = call.ArgAt<string>(0);
            return Task.CompletedTask;
        });
        Settings.SaveAutoPollingAsync(default, default, default).ReturnsForAnyArgs(call =>
        {
            SettingRow ??= new DistillSetting();
            SettingRow.AutoPollingEnabled = call.ArgAt<bool>(0);
            return Task.CompletedTask;
        });
        Settings.SavePollIntervalAsync(default, default, default).ReturnsForAnyArgs(call =>
        {
            SettingRow ??= new DistillSetting();
            SettingRow.PollIntervalMinutes = call.ArgAt<int>(0);
            return Task.CompletedTask;
        });
    }

    internal ManualTimeProvider Time { get; }

    internal IAssistantReadRepository Notes { get; }

    internal IDistillSettingsRepository Settings { get; }

    internal FakeSpeechSettingsRepository Speech { get; } = new();

    internal FakeAssistantActionLog Audit { get; } = new();

    internal FakeAssistantActionTransactions Transactions => _transactions ??= new(Audit);

    internal DistillSetting? SettingRow { get; set; } = new() { NoteLanguage = "de", DailyTokenBudget = 40_000 };

    internal HashSet<Guid> Visible { get; } = [];

    internal HashSet<Guid> Done { get; } = [];

    internal HashSet<Guid> KeptOpen { get; } = [];

    internal bool PassRunning { get; set; }

    internal bool RecoveryRestricted { get; set; }

    internal Exception? FailCommandsWith { get; set; }

    internal Action? OnCommand { get; set; }

    internal List<object> Commands { get; } = [];

    internal Guid AddNote(bool done = false, bool keptOpen = false)
    {
        var id = Guid.NewGuid();
        Visible.Add(id);
        if (done)
        {
            Done.Add(id);
        }

        if (keptOpen)
        {
            KeptOpen.Add(id);
        }

        return id;
    }

    internal AssistantActionExecutor Executor() =>
        new(this, Notes, CurrentValues(), Audit, Transactions, Time, Session(), NullLogger<AssistantActionExecutor>.Instance);

    internal IOwnerSessionState Session()
    {
        var session = Substitute.For<IOwnerSessionState>();
        session.RecoveryRestricted.Returns(_ => RecoveryRestricted);
        return session;
    }

    internal PendingAssistantActionStore Store => _store ??= new PendingAssistantActionStore(Time);

    internal AssistantActionTurnState Turn { get; set; } = new();

    internal bool PollingEnabledByServer { get; set; } = true;

    internal AssistantActionService Service() => new(Store, Executor(), Notes);

    internal AssistantActionProposer Proposer() => new(Store, Service(), Notes, CurrentValues(), Turn, Time);

    internal AssistantActionCurrentValues CurrentValues()
    {
        var options = Microsoft.Extensions.Options.Options.Create(
            new DistillOptions { NoteLanguage = "en", DailyTokenBudget = 2_000_000, PollingEnabled = PollingEnabledByServer });
        return new(Settings, options, Speech, TestSpeechTarget.Create(), new PollingScheduleProvider(Settings, options));
    }

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        Commands.Add(request);
        OnCommand?.Invoke();
        if (FailCommandsWith is not null)
        {
            return Task.FromException<TResponse>(FailCommandsWith);
        }

        object result = request switch
        {
            StartPipelinePassCommand => PassRunning ? StartPipelinePassResult.AlreadyRunning : StartPipelinePassResult.Started,
            SetNoteFactCommand fact => SetFact(fact),
            SetDailyTokenBudgetCommand budget => Apply(() => Settings.SaveDailyTokenBudgetAsync(budget.DailyTokenBudget, default, default), 0),
            SetNoteLanguageCommand language => Apply(() => Settings.SaveNoteLanguageAsync(language.NoteLanguage, default, default), string.Empty),
            SetSpokenRepliesCommand spoken => Apply(() => SaveSpeech(spoken: spoken.SpokenReplies), false),
            SetReplyVoiceCommand voice => Apply(() => SaveSpeech(voice: voice.ReplyVoice), string.Empty),
            SetAutoPollingCommand polling => Apply(() => Settings.SaveAutoPollingAsync(polling.AutoPollingEnabled, default, default), false),
            SetPollIntervalCommand interval => Apply(() => Settings.SavePollIntervalAsync(interval.PollIntervalMinutes, default, default), 0),
            _ => throw new InvalidOperationException("The test world does not know this request."),
        };
        return Task.FromResult((TResponse)result);
    }

    private NoteFactResult SetFact(SetNoteFactCommand command)
    {
        if (!Visible.Contains(command.MessageRefId))
        {
            return NoteFactResult.UnknownNote;
        }

        var set = command.Fact == NoteFact.Done ? Done : KeptOpen;
        if (command.Set)
        {
            set.Add(command.MessageRefId);
        }
        else
        {
            set.Remove(command.MessageRefId);
        }

        return NoteFactResult.Changed;
    }

    private static object Apply(Func<Task> write, object answer)
    {
        write().GetAwaiter().GetResult();
        return answer;
    }

    private Task SaveSpeech(bool? spoken = null, string? voice = null)
    {
        var target = TestSpeechTarget.Create().Resolve(Speech.Stored);
        return Speech.SaveAsync(target.Engine, spoken ?? target.SpokenReplies, voice ?? target.ReplyVoice, null, null, default, default);
    }
}
