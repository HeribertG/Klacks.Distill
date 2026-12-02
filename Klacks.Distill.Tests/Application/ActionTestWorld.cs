// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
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
internal sealed class ActionTestWorld : IMediator, INoteStateRepository
{
    internal static readonly DateTimeOffset Start = new(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

    internal ActionTestWorld()
    {
        Time = new ManualTimeProvider(Start);
        Notes = Substitute.For<IAssistantReadRepository>();
        Notes.FindNoteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Visible.Contains(call.Arg<Guid>()) ? AssistantSkillTestSupport.Note(call.Arg<Guid>()) : null);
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
    }

    internal ManualTimeProvider Time { get; }

    internal IAssistantReadRepository Notes { get; }

    internal IDistillSettingsRepository Settings { get; }

    internal FakeSpeechSettingsRepository Speech { get; } = new();

    internal FakeAssistantActionLog Audit { get; } = new();

    internal DistillSetting? SettingRow { get; set; } = new() { NoteLanguage = "de", DailyTokenBudget = 40_000 };

    internal HashSet<Guid> Visible { get; } = [];

    internal HashSet<Guid> Done { get; } = [];

    internal HashSet<Guid> KeptOpen { get; } = [];

    internal bool PassRunning { get; set; }

    internal Exception? FailCommandsWith { get; set; }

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
        new(this, Notes, this, CurrentValues(), Audit, Time, NullLogger<AssistantActionExecutor>.Instance);

    internal AssistantActionCurrentValues CurrentValues() =>
        new(Settings, Microsoft.Extensions.Options.Options.Create(new DistillOptions { NoteLanguage = "en", DailyTokenBudget = 2_000_000 }),
            Speech, TestSpeechTarget.Create());

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        Commands.Add(request);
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
            _ => throw new InvalidOperationException("The test world does not know this request."),
        };
        return Task.FromResult((TResponse)result);
    }

    public Task<bool> SetFactAsync(Guid messageRefId, NoteFact fact, DateTime? setUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<NoteStateCounts> CountByStateAsync(
        NoteSelection selection, DateTime listedAtUtc, CancellationToken cancellationToken,
        bool hideExpired = false) => throw new NotSupportedException();

    public Task<MarkShownNotesDoneOutcome> MarkShownDoneAsync(
        NoteSelection selection, NoteStateFilter state, int shownCount, string shownDigest,
        DateTime listedAtUtc, DateTime doneUtc, CancellationToken cancellationToken, bool hideExpired = false) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Guid>> ListWithFactAsync(
        IReadOnlyCollection<Guid> messageRefIds, NoteFact fact, CancellationToken cancellationToken)
    {
        var set = fact == NoteFact.Done ? Done : KeptOpen;
        return Task.FromResult<IReadOnlyList<Guid>>(messageRefIds.Where(set.Contains).ToList());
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
        return Speech.SaveAsync(target.Engine, spoken ?? target.SpokenReplies, voice ?? target.ReplyVoice, default, default);
    }
}
