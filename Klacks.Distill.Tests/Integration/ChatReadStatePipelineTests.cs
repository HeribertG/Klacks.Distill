// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The read state of Slack and Telegram notes in a real pass (feature F37) over the test database with a fake chat reader: a pass asks
/// for the stored notes of the account only while one of its switches is on, never for a done or an old note, and stores what the
/// reader answers; the note-state rule then shows it as for mail.
/// </summary>
[TestFixture]
public class ChatReadStatePipelineTests
{
    private const int Budget = 1000;
    private const int NoteLifetimeDays = 90;
    private const string SlackToken = "xoxp-1111-2222-token-marker-f37a";
    private const string FirstId = "D0CONV01:1795766400.000001";
    private const string SecondId = "D0CONV01:1795766400.000002";

    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid SlackAccount = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private FakeChatSourceReader _chatReader = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _chatReader = new FakeChatSourceReader();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
    }

    [Test]
    public async Task A_later_pass_asks_for_the_stored_note_and_stores_read_and_answered()
    {
        await AddSlackAccountAsync();
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(FirstId)];
        await RunAsync();
        _chatReader.ReadStateRequests.ShouldHaveSingleItem().ShouldNotBeNull().ShouldBeEmpty();
        _chatReader.MessagesByAccount.Clear();
        _chatReader.ReadStatesByAccount[SlackAccount] = new ChatReadStateCheck(
            new Dictionary<string, SourceReadState>(StringComparer.Ordinal) { [FirstId] = SourceReadState.Read },
            new HashSet<string>(StringComparer.Ordinal) { FirstId });

        await RunAsync();

        var asked = _chatReader.ReadStateRequests[^1].ShouldNotBeNull().ShouldHaveSingleItem();
        asked.ExternalId.ShouldBe(FirstId);
        asked.ChatContext.ShouldBe(ChatContext.DirectMessage);
        asked.SourceAnswered.ShouldBeFalse();
        var note = await SingleNoteAsync();
        note.SourceReadState.ShouldBe(SourceReadState.Read);
        note.SourceAnswered.ShouldBeTrue();
        note.SourceCheckedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task With_both_switches_off_nothing_is_asked()
    {
        await AddSlackAccountAsync(stepBack: false);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(FirstId)];
        await RunAsync();
        _chatReader.MessagesByAccount.Clear();

        await RunAsync();

        _chatReader.ReadStateRequests.ShouldAllBe(request => request == null);
    }

    [Test]
    public async Task An_unread_answer_brings_a_read_note_back_and_an_answered_note_is_never_set_back()
    {
        await AddSlackAccountAsync();
        await SeedNoteAsync(FirstId, Now.AddHours(-1), done: false);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.MessageNotes.ExecuteUpdateAsync(setters => setters
                .SetProperty(note => note.SourceReadState, SourceReadState.Read)
                .SetProperty(note => note.SourceReadUtc, Now.AddHours(-1))
                .SetProperty(note => note.SourceAnswered, true));
        }

        _chatReader.ReadStatesByAccount[SlackAccount] = new ChatReadStateCheck(
            new Dictionary<string, SourceReadState>(StringComparer.Ordinal) { [FirstId] = SourceReadState.Unread },
            new HashSet<string>(StringComparer.Ordinal));

        await RunAsync();

        var note = await SingleNoteAsync();
        note.SourceReadState.ShouldBe(SourceReadState.Unread);
        note.SourceReadUtc.ShouldBeNull();
        note.SourceAnswered.ShouldBeTrue();
    }

    [Test]
    public async Task The_candidates_leave_out_done_old_and_expired_notes_and_come_newest_first()
    {
        await AddSlackAccountAsync();
        await SeedNoteAsync(FirstId, Now.AddDays(-1));
        await SeedNoteAsync(SecondId, Now.AddHours(-1));
        await SeedNoteAsync("D0CONV01:1795766400.000003", Now.AddHours(-2), done: true);
        await SeedNoteAsync("D0CONV01:1795766400.000004", Now.AddDays(-ChatReadStateDefaults.CheckDays - 1));
        await SeedNoteAsync("D0CONV01:1795766400.000005", Now.AddHours(-3), expired: true);
        await using var context = TestDatabase.CreateContext();

        var candidates = await new MailReadStateRepository(context).ListChatCheckCandidatesAsync(
            SlackAccount, Now.AddDays(-ChatReadStateDefaults.CheckDays), Now, ChatReadStateDefaults.MaxCandidatesPerPass, CancellationToken.None);

        candidates.Select(candidate => candidate.ExternalId).ShouldBe([SecondId, FirstId]);
    }

    private async Task AddSlackAccountAsync(bool stepBack = true)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = _protector.Protect(SlackToken),
            IsEnabled = true, CreatedUtc = Now.AddDays(-30), ExternalTeamId = "T0TEAM01", ExternalUserId = "U0SELF01",
            ChatBacklogBoundaryUtc = Now.AddDays(-30), ChatBacklogClosedUtc = Now.AddDays(-20),
            StepBackWhenRead = stepBack, StepBackWhenAnswered = stepBack,
        });
        await context.SaveChangesAsync();
    }

    private static async Task SeedNoteAsync(string externalId, DateTime receivedUtc, bool done = false, bool expired = false)
    {
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = externalId, Platform = MessagePlatform.Slack,
            ChatContext = ChatContext.DirectMessage, SenderName = "Anna", SenderAddress = "U0ANNA01", Subject = "Anna",
            ReceivedUtc = receivedUtc, State = ProcessingState.Distilled, CreatedUtc = receivedUtc,
        };
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = 3, Kind = NoteKind.Request,
            Reason = "Reason", Language = "en", CreatedUtc = receivedUtc,
            ExpiresUtc = expired ? Now.AddMinutes(-1) : Now.AddDays(NoteLifetimeDays), DoneUtc = done ? Now : null,
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
    }

    private static async Task<MessageNote> SingleNoteAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.AsNoTracking().SingleAsync();
    }

    private async Task<PipelineRunResult> RunAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var pipeline = new DistillPipeline(
            new SourceAccountRepository(context),
            new MessageRepository(context),
            new LlmUsageRepository(context),
            new FakeSourceReader(),
            _chatReader,
            new ChatCursorRepository(context),
            new FakeDistiller(),
            new FakeBulkChecker(),
            new MailboxCredentialResolver(
                new SourceAccountRepository(context),
                _protector,
                Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
                Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
                NullLogger<MailboxCredentialResolver>.Instance),
            new FixedClock(Now),
            new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance,
            readStates: new MailReadStateRepository(context));
        return await pipeline.RunOnceAsync(CancellationToken.None);
    }

    private static SourceMessage Chat(string externalId) => new(
        0, externalId, "Anna", "U0ANNA01", "Anna", Now, "Hallo Distill", false, MessagePlatform.Slack, ChatContext.DirectMessage, []);
}
