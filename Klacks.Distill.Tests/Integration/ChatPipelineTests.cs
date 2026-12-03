// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Passes over mail and Slack accounts on the real test database, with fake readers and a fake distiller (or the real distiller and
/// bulk checker over a provider that must never be called).
/// </summary>
[TestFixture]
public class ChatPipelineTests
{
    private const int Budget = 1000;
    private const string SlackToken = "xoxp-1111-2222-token-marker-5f6a";
    private const string SecondSlackToken = "xoxp-3333-4444-token-marker-9c1d";
    private const string RenewedSlackToken = "xoxp-5555-6666-token-marker-2e8b";
    private const string Conversation = "D0CONV01";
    private const string AnnaId = "U0ANNA01";
    private const string TsPrefix = "1795766400.00000";
    private const string ParentTs = "1795766300.000001";
    private const string OldCursorTs = "1795766000.000009";
    private const string LaterCursorTs = "1795766900.000001";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid SecondSlackAccount = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private DistillDbContext _context = null!;
    private FakeSourceReader _mailReader = null!;
    private FakeChatSourceReader _chatReader = null!;
    private FakeDistiller _distiller = null!;
    private FakeBulkChecker _bulkChecker = null!;
    private FakeLlmProviderFactory _llmFactory = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _mailReader = new FakeSourceReader();
        _chatReader = new FakeChatSourceReader();
        _distiller = new FakeDistiller();
        _bulkChecker = new FakeBulkChecker();
        _llmFactory = new FakeLlmProviderFactory();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _context.SourceAccounts.AddRange(NewMailAccount(), NewSlackAccount());
        await _context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task A_slack_account_is_never_handed_to_the_mail_reader_and_mail_is_still_read()
    {
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];
        _mailReader.MessagesByAccount[SlackAccount] = [MailMessage(11)];

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _mailReader.ReadAccountIds.ShouldBe([MailAccount]);
        _chatReader.ReadAccountIds.ShouldBe([SlackAccount]);
        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync(account => account.Id == MailAccount)).LastSeenUid.ShouldBe(10);
    }

    [TestCase(SourceKind.Imap, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Imap, (SourceAuthKind)99)]
    [TestCase((SourceKind)99, SourceAuthKind.Password)]
    [TestCase(SourceKind.Slack, SourceAuthKind.Password)]
    [TestCase((SourceKind)99, SourceAuthKind.SlackUserToken)]
    public async Task An_account_whose_kinds_are_not_a_known_pair_is_neither_resolved_nor_read(SourceKind kind, SourceAuthKind authKind)
    {
        var account = NewMailAccount();
        account.Kind = kind;
        account.AuthKind = authKind;
        var accounts = Substitute.For<ISourceAccountRepository>();
        accounts.ListEnabledAsync(Arg.Any<CancellationToken>()).Returns([account]);
        var credentials = Substitute.For<IMailboxCredentialResolver>();
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];
        _chatReader.MessagesByAccount[MailAccount] = [Chat(1, ChatContext.DirectMessage)];
        var pipeline = new DistillPipeline(
            accounts, new MessageRepository(_context), new LlmUsageRepository(_context), _mailReader, _chatReader,
            new ChatCursorRepository(_context), _distiller, _bulkChecker, credentials, new FixedClock(Now), _llmFactory,
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance);

        await pipeline.RunOnceAsync(CancellationToken.None);

        _mailReader.ReadAccountIds.ShouldBeEmpty();
        _chatReader.ReadAccountIds.ShouldBeEmpty();
        await credentials.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
        await accounts.Received(1).SaveSyncStateAsync(
            account.Id, account.UidValidity, account.LastSeenUid, SourceAccountErrors.UnsupportedSourceKind, Now, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_telegram_account_is_handed_to_the_chat_reader_in_notify_only_mode_and_never_to_the_mail_reader()
    {
        var account = NewMailAccount();
        account.Kind = SourceKind.Telegram;
        account.AuthKind = SourceAuthKind.TelegramSession;
        account.ProcessingMode = SourceProcessingMode.NotifyOnly;
        account.ProtectedSecret = _protector.Protect(TelegramStoredSecret.From("0123456789abcdef0123456789abcdef", [1]).Serialize());
        var accounts = Substitute.For<ISourceAccountRepository>();
        accounts.ListEnabledAsync(Arg.Any<CancellationToken>()).Returns([account]);
        accounts.FindProcessingStateAsync(account.Id, Arg.Any<CancellationToken>()).Returns(new AccountProcessingState(
            SourceKind.Telegram, SourceProcessingMode.NotifyOnly, true, true, false));
        var credentials = Substitute.For<IMailboxCredentialResolver>();
        credentials.ResolveAsync(account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken("{}")));
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];
        var pipeline = new DistillPipeline(
            accounts, new MessageRepository(_context), new LlmUsageRepository(_context), _mailReader, _chatReader,
            new ChatCursorRepository(_context), _distiller, _bulkChecker, credentials, new FixedClock(Now), _llmFactory,
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance);

        await pipeline.RunOnceAsync(CancellationToken.None);

        _mailReader.ReadAccountIds.ShouldBeEmpty();
        _chatReader.ReadAccountIds.ShouldBe([account.Id]);
        _chatReader.Modes.ShouldBe([SourceProcessingMode.NotifyOnly]);
        await accounts.DidNotReceive().SaveSyncStateAsync(
            account.Id, Arg.Any<long?>(), Arg.Any<long?>(), SourceAccountErrors.UnsupportedSourceKind, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_chat_message_never_stores_a_message_id_even_when_a_reader_sets_one()
    {
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage) with { InternetMessageId = "<chat-marker@example.org>" }];

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().SingleAsync()).InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task A_reader_that_lies_that_a_slack_message_is_from_telegram_gets_nothing_stored_and_no_model_call()
    {
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage) with { Platform = MessagePlatform.Telegram }];

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _distiller.DistilledExternalIds.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(0);
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
        (await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == SlackAccount)).LastError
            .ShouldBe(nameof(SourcePlatformMismatchException));
    }

    [Test]
    public async Task A_reader_that_lies_about_the_platform_ends_the_chat_pass_every_time_and_never_counts_toward_a_skip()
    {
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage) with { Platform = MessagePlatform.Telegram }];
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail + 1; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);

            await using var check = TestDatabase.CreateContext();
            (await check.MessageRefs.CountAsync()).ShouldBe(0);
            (await check.ChatCursors.CountAsync()).ShouldBe(0);
            var account = await check.SourceAccounts.AsNoTracking().SingleAsync(stored => stored.Id == SlackAccount);
            account.LastError.ShouldBe(nameof(SourcePlatformMismatchException));
            account.FailingMailExternalId.ShouldBeNull();
            account.FailingMailPasses.ShouldBe(0);
        }

        _distiller.DistilledExternalIds.ShouldBeEmpty();
    }

    [Test]
    public async Task A_slack_account_removed_while_it_is_read_with_nothing_fetched_stores_no_cursor_and_fails_nothing()
    {
        var capture = new LogCapture();
        _chatReader.DuringFetch = async accountId =>
        {
            await using var other = TestDatabase.CreateContext();
            (await new SourceAccountRepository(other).RemoveAsync(accountId, CancellationToken.None)).ShouldBeTrue();
        };

        await CreatePipeline(logger: new CapturingLogger<DistillPipeline>(capture)).RunOnceAsync(CancellationToken.None);

        _chatReader.ReadAccountIds.ShouldBe([SlackAccount]);
        capture.Messages.ShouldNotContain(message => message.Contains("could not be processed", StringComparison.Ordinal));
        await using var check = TestDatabase.CreateContext();
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_slack_account_disabled_while_it_is_read_keeps_its_stored_error_and_writes_no_cursor()
    {
        await _context.SourceAccounts.Where(account => account.Id == SlackAccount)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.LastError, SourceAccountErrors.SlackRateLimited));
        _chatReader.DuringFetch = async accountId =>
        {
            await using var other = TestDatabase.CreateContext();
            await other.SourceAccounts.Where(account => account.Id == accountId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.IsEnabled, false));
        };

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == SlackAccount);
        stored.LastError.ShouldBe(SourceAccountErrors.SlackRateLimited);
        stored.LastSyncUtc.ShouldBeNull();
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_flagged_message_without_text_delivered_again_in_distill_mode_gets_the_label_key_as_its_gist()
    {
        await SeedPendingChatRefAsync(5, excludedFromAi: true);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(5, ChatContext.Mention, string.Empty) with { ContentLabel = NotifyPreviewLabels.Photo }];

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Notified.ShouldBe(1);
        _distiller.DistilledExternalIds.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.SingleAsync();
        note.Gist.ShouldBe(NotifyPreviewLabels.Photo);
        note.GistKind.ShouldBe(NoteGistKind.ContentLabel);
    }

    [Test]
    public async Task A_waiting_message_that_keeps_failing_uses_its_attempts_and_does_not_block_the_newer_ones()
    {
        var oldest = await SeedWaitingAsync(1, minutesAgo: 30);
        var newer = await SeedWaitingAsync(2, minutesAgo: 20);
        var newest = await SeedWaitingAsync(3, minutesAgo: 10);
        _chatReader.StoredStatuses[oldest.ExternalId] = ChatStoredStatus.Failed;
        _chatReader.StoredMessages[newer.ExternalId] = Chat(2, ChatContext.Mention);
        _chatReader.StoredMessages[newest.ExternalId] = Chat(3, ChatContext.Mention);

        var first = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        first.Distilled.ShouldBe(2);
        _distiller.DistilledExternalIds.ShouldBe([newer.ExternalId, newest.ExternalId]);
        (await ReadRefAsync(oldest.Id)).Attempts.ShouldBe(1);
        (await ReadRefAsync(oldest.Id)).State.ShouldBe(ProcessingState.Pending);

        for (var pass = 1; pass < PipelineDefaults.MaxMessageAttempts; pass++)
        {
            await CreatePipeline().RunOnceAsync(CancellationToken.None);
        }

        (await ReadRefAsync(oldest.Id)).State.ShouldBe(ProcessingState.Failed);
        await using var check = TestDatabase.CreateContext();
        var failed = await new MessageRepository(check).ListFailedAsync(new FailedListFilter(), CancellationToken.None);
        failed.Items.ShouldContain(item => item.MessageRefId == oldest.Id);
    }

    [Test]
    public async Task Mail_accounts_are_read_before_chat_accounts_and_each_group_keeps_its_order()
    {
        await AddSecondSlackAccountAsync();
        await using (var rename = TestDatabase.CreateContext())
        {
            (await rename.SourceAccounts.SingleAsync(account => account.Id == SlackAccount)).DisplayName = "A Slack";
            (await rename.SourceAccounts.SingleAsync(account => account.Id == SecondSlackAccount)).DisplayName = "B Slack";
            (await rename.SourceAccounts.SingleAsync(account => account.Id == MailAccount)).DisplayName = "Z Mail";
            await rename.SaveChangesAsync();
        }

        var order = new List<Guid>();
        _mailReader.ReadOrder = order;
        _chatReader.ReadOrder = order;

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        order.ShouldBe([MailAccount, SlackAccount, SecondSlackAccount]);
    }

    [Test]
    public async Task Mail_and_slack_are_read_in_one_pass_and_a_failing_one_does_not_stop_the_other()
    {
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage)];
        _chatReader.FailingAccounts.Add(SlackAccount);

        var first = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        first.Distilled.ShouldBe(1);
        (await ReadAccountAsync(SlackAccount)).LastError.ShouldBe(nameof(IOException));

        _chatReader.FailingAccounts.Clear();
        _mailReader.FailingAccounts.Add(MailAccount);
        var second = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        second.Distilled.ShouldBe(1);
        _distiller.DistilledExternalIds.ShouldContain(ExternalId(1));
        (await ReadAccountAsync(MailAccount)).LastError.ShouldBe(nameof(IOException));
        (await ReadAccountAsync(SlackAccount)).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_failing_slack_account_does_not_stop_another_slack_account_or_mail_and_each_reports_its_own_state()
    {
        await AddSecondSlackAccountAsync();
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage)];
        _chatReader.MessagesByAccount[SecondSlackAccount] = [Chat(2, ChatContext.DirectMessage)];
        _chatReader.FailingAccounts.Add(SlackAccount);

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _chatReader.ReadAccountIds.ShouldBe([SlackAccount, SecondSlackAccount], ignoreOrder: true);
        result.Distilled.ShouldBe(2);
        _distiller.DistilledExternalIds.ShouldContain(ExternalId(2));
        _distiller.DistilledExternalIds.ShouldNotContain(ExternalId(1));
        (await ReadAccountAsync(SlackAccount)).LastError.ShouldBe(nameof(IOException));
        (await ReadAccountAsync(SecondSlackAccount)).LastError.ShouldBeNull();
        (await ReadAccountAsync(MailAccount)).LastError.ShouldBeNull();
        await using var check = TestDatabase.CreateContext();
        (await check.ChatCursors.Select(cursor => cursor.SourceAccountId).ToListAsync()).ShouldBe([SecondSlackAccount]);
    }

    [TestCase(SourceAccountErrors.SlackRateLimited)]
    [TestCase(SourceAccountErrors.SlackUnavailable)]
    public async Task A_slack_account_stopped_by_its_source_reports_it_and_the_other_accounts_are_read(string lastError)
    {
        await AddSecondSlackAccountAsync();
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];
        _chatReader.LastErrors[SlackAccount] = lastError;
        _chatReader.MessagesByAccount[SecondSlackAccount] = [Chat(2, ChatContext.DirectMessage)];

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(2);
        (await ReadAccountAsync(SlackAccount)).LastError.ShouldBe(lastError);
        (await ReadAccountAsync(SecondSlackAccount)).LastError.ShouldBeNull();
        (await ReadAccountAsync(MailAccount)).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_slack_message_delivered_twice_is_stored_and_distilled_once_and_the_cursors_are_saved()
    {
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.ThreadReply)];

        await CreatePipeline().RunOnceAsync(CancellationToken.None);
        var second = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        second.Distilled.ShouldBe(0);
        _distiller.DistilledExternalIds.ShouldBe([ExternalId(1)]);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.ChatContext.ShouldBe(ChatContext.ThreadReply);
        stored.ChatThreadTs.ShouldBe(ParentTs);
        stored.Platform.ShouldBe(MessagePlatform.Slack);
        stored.ExcludedFromAi.ShouldBeFalse();
        var note = await check.MessageNotes.SingleAsync();
        note.WithoutAi.ShouldBeFalse();
        note.GistKind.ShouldBe(NoteGistKind.Summary);
        (await check.ChatCursors.SingleAsync()).LastTs.ShouldBe(FakeChatSourceReader.FakeCursorTs);
        _chatReader.KnownIds[1].ShouldContain(ExternalId(1));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Notify_only_writes_its_notes_with_a_budget_of_zero_or_no_model_and_never_touches_a_provider(bool modelConfigured)
    {
        await SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true);
        var provider = Substitute.For<ILLMProvider>();
        _llmFactory.Provider = provider;
        _llmFactory.Configured = modelConfigured;
        _chatReader.MessagesByAccount[SlackAccount] =
            [Chat(1, ChatContext.DirectMessage, "Kommst du morgen?"), Chat(2, ChatContext.ThreadReply), Chat(3, ChatContext.Mention, isBulk: true)];

        var result = await CreatePipeline(settings: new EffectiveDistillSettings("de", 0, StartGreetingMode.Model), realModelComponents: true)
            .RunOnceAsync(CancellationToken.None);

        result.Notified.ShouldBe(3);
        result.Distilled.ShouldBe(0);
        result.SkippedNoLlm.ShouldBe(0);
        result.SkippedForBudget.ShouldBe(0);
        result.Bulk.ShouldBe(0);
        await provider.DidNotReceiveWithAnyArgs().ProcessAsync(default!, default);
        await provider.DidNotReceiveWithAnyArgs().ValidateApiKeyAsync(default!);
        _chatReader.Modes.ShouldBe([SourceProcessingMode.NotifyOnly]);
        await using var check = TestDatabase.CreateContext();
        (await check.LlmUsageDays.CountAsync()).ShouldBe(0);
        (await check.MessageRefs.ToListAsync()).ShouldAllBe(message => message.ExcludedFromAi && message.State == ProcessingState.Distilled);
        var notes = await check.MessageNotes.OrderByDescending(note => note.Importance).ThenBy(note => note.Gist).ToListAsync();
        notes.Count.ShouldBe(3);
        notes.ShouldAllBe(note => note.WithoutAi && note.Kind == NoteKind.Notification && note.Language == "und");
        notes.ShouldAllBe(note => note.GistKind == NoteGistKind.Preview);
        notes[0].Gist.ShouldBe("Hallo Distill");
        notes[1].Gist.ShouldBe("Kommst du morgen?");
        notes[1].Importance.ShouldBe(4);
        notes[1].Topic.ShouldBe("Neue Nachricht von Anna");
        notes[2].Importance.ShouldBe(3);
    }

    [Test]
    public async Task With_the_preview_switched_off_a_notify_only_note_has_the_fixed_sentence()
    {
        await SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage, "should never be stored")];

        await CreatePipeline(settings: new EffectiveDistillSettings("de", Budget, StartGreetingMode.Model)).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.SingleAsync();
        note.Gist.ShouldBe("Anna hat dir direkt geschrieben.");
        note.GistKind.ShouldBe(NoteGistKind.Template);
    }

    [Test]
    public async Task A_sender_without_a_resolved_name_gets_the_someone_wording_and_the_list_shows_an_empty_name_with_the_id_as_address()
    {
        await SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.Mention) with { SenderName = string.Empty }];

        await CreatePipeline(settings: new EffectiveDistillSettings("en", Budget, StartGreetingMode.Model)).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.SingleAsync();
        note.Topic.ShouldBe("New message");
        note.Gist.ShouldBe("Someone mentioned you in #general.");
        var listed = (await new MessageRepository(check).ListNotesAsync(new NoteListFilter(), CancellationToken.None)).Items.Single();
        listed.SenderName.ShouldBeEmpty();
        listed.SenderAddress.ShouldBe(AnnaId);
        listed.WithoutAi.ShouldBeTrue();
        listed.GistKind.ShouldBe(NoteGistKind.Template);
    }

    [Test]
    public async Task The_ai_flag_is_set_at_capture_and_kept_after_the_account_switches_back_to_distill()
    {
        await SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage)];
        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        await SetModeAsync(SourceProcessingMode.Distill, previewEnabled: true);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage), Chat(2, ChatContext.DirectMessage)];
        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        _distiller.DistilledExternalIds.ShouldBe([ExternalId(2)]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == ExternalId(1))).ExcludedFromAi.ShouldBeTrue();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == ExternalId(2))).ExcludedFromAi.ShouldBeFalse();
    }

    [Test]
    public async Task A_waiting_message_of_an_account_switched_to_notify_only_gets_the_template_without_a_source_call_or_a_model()
    {
        var waiting = Chat(1, ChatContext.Mention);
        _chatReader.MessagesByAccount[SlackAccount] = [waiting];
        _distiller.ExternalIdsWithoutNote.Add(waiting.ExternalId);
        await CreatePipeline().RunOnceAsync(CancellationToken.None);
        int usedBefore;
        await using (var before = TestDatabase.CreateContext())
        {
            usedBefore = await before.LlmUsageDays.SumAsync(day => day.InputTokens + day.OutputTokens);
        }

        await SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true);
        _chatReader.MessagesByAccount[SlackAccount] = [];
        _chatReader.StoredMessages[waiting.ExternalId] = waiting;
        var result = await CreatePipeline(settings: new EffectiveDistillSettings("en", 0, StartGreetingMode.Model)).RunOnceAsync(CancellationToken.None);

        result.Notified.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        _chatReader.StoredFetches.ShouldBeEmpty();
        _distiller.DistilledExternalIds.ShouldBe([waiting.ExternalId]);
        await using var check = TestDatabase.CreateContext();
        (await check.LlmUsageDays.SumAsync(day => day.InputTokens + day.OutputTokens)).ShouldBe(usedBefore);
        var stored = await check.MessageRefs.SingleAsync();
        stored.ExcludedFromAi.ShouldBeFalse();
        stored.State.ShouldBe(ProcessingState.Distilled);
        var note = await check.MessageNotes.SingleAsync();
        note.Gist.ShouldBe("Anna mentioned you in #general.");
        note.WithoutAi.ShouldBeTrue();
        note.GistKind.ShouldBe(NoteGistKind.Template);
    }

    [Test]
    public async Task A_waiting_message_is_read_again_and_distilled_and_one_gone_at_the_source_fails_without_an_attempt()
    {
        var found = Chat(1, ChatContext.DirectMessage);
        var gone = Chat(2, ChatContext.DirectMessage);
        _chatReader.MessagesByAccount[SlackAccount] = [found, gone];
        _distiller.ExternalIdsWithoutNote.UnionWith([found.ExternalId, gone.ExternalId]);
        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _distiller.ExternalIdsWithoutNote.Clear();
        _chatReader.MessagesByAccount[SlackAccount] = [];
        _chatReader.StoredMessages[found.ExternalId] = found;
        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        result.Failed.ShouldBe(1);
        _chatReader.StoredFetches.ShouldBe([found.ExternalId, gone.ExternalId], ignoreOrder: true);
        await using var check = TestDatabase.CreateContext();
        var goneRef = await check.MessageRefs.SingleAsync(message => message.ExternalId == gone.ExternalId);
        goneRef.State.ShouldBe(ProcessingState.Failed);
        goneRef.Attempts.ShouldBe(1);
    }

    [Test]
    public async Task A_message_that_never_gets_a_note_fails_after_the_last_attempt_through_the_re_read()
    {
        var hard = Chat(1, ChatContext.DirectMessage);
        _chatReader.MessagesByAccount[SlackAccount] = [hard];
        _chatReader.StoredMessages[hard.ExternalId] = hard;
        _distiller.ExternalIdsWithoutNote.Add(hard.ExternalId);
        await CreatePipeline().RunOnceAsync(CancellationToken.None);
        _chatReader.MessagesByAccount[SlackAccount] = [];

        for (var pass = 1; pass < PipelineDefaults.MaxMessageAttempts; pass++)
        {
            await CreatePipeline().RunOnceAsync(CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).State.ShouldBe(ProcessingState.Failed);
        _distiller.DistilledExternalIds.Count.ShouldBe(PipelineDefaults.MaxMessageAttempts);
    }

    [Test]
    public async Task Without_a_usable_model_a_slack_message_waits_without_an_attempt_and_the_cursor_moves_on()
    {
        _llmFactory.Configured = false;
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage), Chat(2, ChatContext.DirectMessage)];

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.SkippedNoLlm.ShouldBe(2);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.ToListAsync()).ShouldAllBe(message => message.State == ProcessingState.Pending && message.Attempts == 0);
        (await check.ChatCursors.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_refused_token_marks_the_account_like_a_revoked_sign_in_stores_no_cursor_and_the_next_pass_does_not_read()
    {
        _chatReader.SignInRequiredAccounts.Add(SlackAccount);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage)];
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];

        var first = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        first.Distilled.ShouldBe(1);
        var account = await ReadAccountAsync(SlackAccount);
        account.NeedsSignIn.ShouldBeTrue();
        account.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        await using (var check = TestDatabase.CreateContext())
        {
            (await check.ChatCursors.CountAsync()).ShouldBe(0);
            (await check.MessageRefs.CountAsync(message => message.SourceAccountId == SlackAccount)).ShouldBe(0);
        }

        _chatReader.SignInRequiredAccounts.Clear();
        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _chatReader.ReadAccountIds.ShouldBe([SlackAccount]);
        (await ReadAccountAsync(SlackAccount)).LastError.ShouldBe(SourceAccountErrors.SignInRequired);
    }

    [Test]
    public async Task A_refused_token_after_which_a_renewal_landed_leaves_no_stale_sign_in_error()
    {
        _chatReader.SignInRequiredAccounts.Add(SlackAccount);
        _chatReader.DuringFetch = async accountId =>
        {
            await using var other = TestDatabase.CreateContext();
            (await new SourceAccountRepository(other).SaveRenewedSlackTokenAsync(
                accountId, "T0TEAM01", "U0SELF01", _protector.Protect(RenewedSlackToken), CancellationToken.None)).ShouldBeTrue();
        };

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        var account = await ReadAccountAsync(SlackAccount);
        account.NeedsSignIn.ShouldBeFalse();
        account.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_lost_session_is_flagged_against_the_secret_the_reader_reports_it_used()
    {
        var renewed = _protector.Protect(RenewedSlackToken);
        _chatReader.SignInRequiredAccounts.Add(SlackAccount);
        _chatReader.UsedProtectedSecrets[SlackAccount] = renewed;
        _chatReader.DuringFetch = async accountId =>
        {
            await using var other = TestDatabase.CreateContext();
            (await new SourceAccountRepository(other).SaveRenewedSlackTokenAsync(
                accountId, "T0TEAM01", "U0SELF01", renewed, CancellationToken.None)).ShouldBeTrue();
        };

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        var account = await ReadAccountAsync(SlackAccount);
        account.NeedsSignIn.ShouldBeTrue();
        account.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
    }

    [Test]
    public async Task A_refused_token_during_the_re_read_after_which_a_renewal_landed_leaves_no_stale_sign_in_error()
    {
        var waiting = await SeedPendingChatRefAsync(1);
        _chatReader.StoredStatuses[waiting.ExternalId] = ChatStoredStatus.SignInRequired;
        _chatReader.DuringFetch = async accountId =>
        {
            await using var other = TestDatabase.CreateContext();
            (await new SourceAccountRepository(other).SaveRenewedSlackTokenAsync(
                accountId, "T0TEAM01", "U0SELF01", _protector.Protect(RenewedSlackToken), CancellationToken.None)).ShouldBeTrue();
        };

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        var account = await ReadAccountAsync(SlackAccount);
        account.NeedsSignIn.ShouldBeFalse();
        account.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_refused_token_during_the_re_read_marks_the_account()
    {
        var waiting = await SeedPendingChatRefAsync(1);
        _chatReader.StoredStatuses[waiting.ExternalId] = ChatStoredStatus.SignInRequired;

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        var account = await ReadAccountAsync(SlackAccount);
        account.NeedsSignIn.ShouldBeTrue();
        account.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
    }

    [Test]
    public async Task The_last_error_of_the_reader_is_written_and_a_rate_limit_skips_the_re_read_but_not_the_template_notes()
    {
        _chatReader.LastErrors[SlackAccount] = SourceAccountErrors.SlackRateLimited;
        await SeedPendingChatRefAsync(9);
        var flagged = await SeedPendingChatRefAsync(8, excludedFromAi: true);

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        (await ReadAccountAsync(SlackAccount)).LastError.ShouldBe(SourceAccountErrors.SlackRateLimited);
        _chatReader.StoredFetches.ShouldBeEmpty();
        result.Notified.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.Id == flagged.Id)).State.ShouldBe(ProcessingState.Distilled);
    }

    [Test]
    public async Task A_pass_that_ends_early_keeps_the_stored_cursor_in_front_of_the_unhandled_rest()
    {
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage)];
        _chatReader.NextCursorTs[SlackAccount] = OldCursorTs;
        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage), Chat(2, ChatContext.DirectMessage)];
        _chatReader.NextCursorTs[SlackAccount] = LaterCursorTs;
        var failing = new FailOnceMessageRepository(new MessageRepository(_context), FailOnceMessageRepository.Target.FirstRefAdd);
        await CreatePipeline(messages: failing).RunOnceAsync(CancellationToken.None);

        (await ReadAccountAsync(SlackAccount)).LastError.ShouldBe(nameof(MessageStorageException));
        await using (var check = TestDatabase.CreateContext())
        {
            (await check.ChatCursors.SingleAsync()).LastTs.ShouldBe(OldCursorTs);
        }

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _distiller.DistilledExternalIds.ShouldBe([ExternalId(1), ExternalId(2)]);
        (await ReadAccountAsync(SlackAccount)).LastError.ShouldBeNull();
        await using var after = TestDatabase.CreateContext();
        (await after.ChatCursors.SingleAsync()).LastTs.ShouldBe(LaterCursorTs);
        (await after.MessageRefs.CountAsync(message => message.State == ProcessingState.Distilled)).ShouldBe(2);
    }

    [Test]
    public async Task A_flagged_reference_never_reaches_the_distiller_or_the_bulk_checker_and_is_marked_failed()
    {
        var flagged = await SeedPendingChatRefAsync(3, excludedFromAi: true);
        await using var context = TestDatabase.CreateContext();
        var messageRef = await context.MessageRefs.SingleAsync(message => message.Id == flagged.Id);
        var account = await context.SourceAccounts.AsNoTracking().SingleAsync(row => row.Id == SlackAccount);
        var logs = new LogCapture();
        var processor = new MessageProcessor(
            new SourceAccountRepository(context), new MessageRepository(context), new LlmUsageRepository(context), _distiller, _bulkChecker,
            new FixedClock(Now), new FixedDistillSettingsProvider(new EffectiveDistillSettings("en", Budget, StartGreetingMode.Model)), new UsageRecordingBreaker(),
            new CapturingLogger<DistillPipeline>(logs));
        var llm = await _llmFactory.ResolveDefaultAsync(CancellationToken.None);
        var counters = new PipelineCounters();

        var bulk = await processor.PreCheckBulkAsync(account, messageRef, Chat(3, ChatContext.Mention), llm, counters, CancellationToken.None);
        var step = await processor.DistillAndStoreAsync(account, messageRef, Chat(3, ChatContext.Mention), llm!, counters, CancellationToken.None);

        bulk.ShouldBe(BulkDecision.Refused);
        step.ShouldBe(DistillStep.AttemptsExhausted);
        _distiller.DistilledExternalIds.ShouldBeEmpty();
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.Id == flagged.Id)).State.ShouldBe(ProcessingState.Failed);
        logs.Entries.ShouldContain(entry => entry.IsError && entry.Message.Contains(flagged.Id.ToString()));
        string.Join("\n", logs.AllText).ShouldNotContain("Hallo Distill");
    }

    [Test]
    public async Task An_account_of_a_kind_without_ai_gets_notes_without_ai_and_its_references_are_excluded_from_ai()
    {
        await using var context = TestDatabase.CreateContext();
        var account = await context.SourceAccounts.AsNoTracking().SingleAsync(row => row.Id == SlackAccount);
        account.Kind = (SourceKind)99;
        var accounts = Substitute.For<ISourceAccountRepository>();
        accounts.FindProcessingStateAsync(SlackAccount, Arg.Any<CancellationToken>())
            .Returns(new AccountProcessingState(account.Kind, account.ProcessingMode, account.NotifyPreviewEnabled, IsEnabled: true));
        var processor = new MessageProcessor(
            accounts, new MessageRepository(context), new LlmUsageRepository(context), _distiller, _bulkChecker, new FixedClock(Now),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings("en", Budget, StartGreetingMode.Model)), new UsageRecordingBreaker(), NullLogger.Instance);
        var counters = new PipelineCounters();
        var llm = await _llmFactory.ResolveDefaultAsync(CancellationToken.None);

        var step = await processor.ProcessMessageAsync(
            account, Chat(4, ChatContext.DirectMessage, isBulk: true), llm, counters, SourceProcessingMode.Distill, CancellationToken.None);

        step.ShouldBe(MessageStep.Passed);
        counters.Notified.ShouldBe(1);
        _distiller.DistilledExternalIds.ShouldBeEmpty();
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).ExcludedFromAi.ShouldBeTrue();
        (await check.MessageNotes.SingleAsync()).WithoutAi.ShouldBeTrue();
        (await check.LlmUsageDays.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_stored_bulk_re_check_never_touches_a_slack_reference()
    {
        var slackBulk = await SeedPendingChatRefAsync(4, state: ProcessingState.Bulk);
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _bulkChecker.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync(message => message.Id == slackBulk.Id);
        stored.BulkPreChecked.ShouldBeFalse();
        stored.BulkCheckTries.ShouldBe(0);
    }

    [Test]
    public async Task A_context_line_of_a_message_excluded_from_ai_is_dropped_before_the_distiller_even_when_a_reader_delivers_it()
    {
        await SeedPendingChatRefAsync(8, excludedFromAi: true, state: ProcessingState.Distilled);
        var message = Chat(1, ChatContext.DirectMessage) with
        {
            Context = [new ChatContextLine(ExternalId(8), "Flagged", "flagged text"), new ChatContextLine(ExternalId(7), "Anna", "allowed text")],
        };
        _chatReader.MessagesByAccount[SlackAccount] = [message];

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        _distiller.Messages.Single().Context!.Select(line => line.ExternalId).ShouldBe([ExternalId(7)]);
        _chatReader.AiExcludedIds.Single().ShouldBe([ExternalId(8)]);
    }

    [Test]
    public async Task Neither_message_text_context_text_nor_a_preview_reaches_a_log_line_in_a_pass_with_failures()
    {
        const string MessageText = "message-text-marker-3c4d";
        const string ContextText = "context-text-marker-5e6f";
        const string PreviewText = "preview-text-marker-7a8b";
        var logs = new LogCapture();
        var withContext = Chat(1, ChatContext.DirectMessage, MessageText) with { Context = [new ChatContextLine(ExternalId(9), "Anna", ContextText)] };
        _chatReader.MessagesByAccount[SlackAccount] = [withContext, Chat(2, ChatContext.Mention, MessageText)];
        _distiller.FailureMessage = MessageText + " " + ContextText;
        _distiller.UidsThatThrow.Add(0);
        await CreatePipeline(new CapturingLogger<DistillPipeline>(logs)).RunOnceAsync(CancellationToken.None);

        await SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(3, ChatContext.DirectMessage, PreviewText)];
        _mailReader.FailingAccounts.Add(MailAccount);
        _mailReader.FailureMessage = PreviewText;
        await CreatePipeline(new CapturingLogger<DistillPipeline>(logs)).RunOnceAsync(CancellationToken.None);

        var logOnly = new[] { ("message text", MessageText), ("context text", ContextText), ("preview", PreviewText) };
        SecretLeakScan.FindLeak([], logOnly, [], logs.Entries).ShouldBeNull();
        logs.Entries.ShouldNotBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var previewRef = await check.MessageRefs.SingleAsync(message => message.ExternalId == ExternalId(3));
        (await check.MessageNotes.SingleAsync(note => note.MessageRefId == previewRef.Id)).Gist.ShouldBe(PreviewText);
    }

    [Test]
    public async Task With_the_preview_switched_off_a_flagged_reference_delivered_again_in_distill_mode_gets_no_message_text()
    {
        const string FullText = "full-text-marker-2d8e";
        await SeedPendingChatRefAsync(1, excludedFromAi: true);
        await SetModeAsync(SourceProcessingMode.Distill, previewEnabled: false);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.Mention, FullText)];

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Notified.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        _distiller.DistilledExternalIds.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.SingleAsync();
        note.Gist.ShouldBe("Anna mentioned you in #general.");
        note.WithoutAi.ShouldBeTrue();
        new[] { note.Topic, note.Gist, note.Reason }.ShouldAllBe(text => !text.Contains(FullText));
    }

    [Test]
    public async Task With_the_preview_switched_off_no_template_note_of_the_account_holds_message_text_in_either_mode()
    {
        const string FullText = "full-text-marker-6b1f";
        await SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage, FullText)];
        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        await SeedPendingChatRefAsync(2, excludedFromAi: true);
        await SetModeAsync(SourceProcessingMode.Distill, previewEnabled: false);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(2, ChatContext.Mention, FullText)];
        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var notes = await check.MessageNotes.ToListAsync();
        notes.Count.ShouldBe(2);
        notes.ShouldAllBe(note => note.WithoutAi && !note.Gist.Contains(FullText) && !note.Topic.Contains(FullText));
        notes.ShouldAllBe(note => note.GistKind == NoteGistKind.Template);
    }

    [TestCase("fr", SourceProcessingMode.NotifyOnly, "Message de groupe", "Anna vous a écrit dans le groupe.")]
    [TestCase("it", SourceProcessingMode.NotifyOnly, "Messaggio di gruppo", "Anna ti ha scritto nel gruppo.")]
    [TestCase("de", SourceProcessingMode.Distill, "Gruppennachricht", null)]
    [TestCase("es", SourceProcessingMode.Distill, "Group message", null)]
    public async Task A_group_message_is_stored_with_the_group_label_of_the_note_language(
        string language, SourceProcessingMode mode, string expectedSubject, string? expectedGist)
    {
        await SetModeAsync(mode, previewEnabled: false);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.GroupMessage)];

        await CreatePipeline(settings: new EffectiveDistillSettings(language, Budget, StartGreetingMode.Model)).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).Subject.ShouldBe(expectedSubject);
        if (expectedGist is not null)
        {
            (await check.MessageNotes.SingleAsync()).Gist.ShouldBe(expectedGist);
        }
    }

    [Test]
    public async Task A_direct_message_and_a_mention_without_a_label_are_stored_with_an_empty_subject()
    {
        await SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
        _chatReader.MessagesByAccount[SlackAccount] =
        [
            Chat(1, ChatContext.DirectMessage) with { SenderName = string.Empty, Subject = string.Empty },
            Chat(2, ChatContext.Mention) with { Subject = string.Empty },
        ];

        await CreatePipeline(settings: new EffectiveDistillSettings("de", Budget, StartGreetingMode.Model)).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.ToListAsync()).ShouldAllBe(message => message.Subject == string.Empty);
        var gists = await check.MessageNotes.Select(note => note.Gist).OrderBy(gist => gist).ToListAsync();
        gists.ShouldBe(["Anna hat dich in einer Unterhaltung erwähnt.", "Jemand hat dir direkt geschrieben."]);
        gists.ShouldAllBe(gist => !gist.Contains(AnnaId));
    }

    [Test]
    public async Task A_distilled_direct_message_is_never_filed_as_noise()
    {
        _distiller.NoteFactory = _ => new DistilledNote("T", "G", null, null, 1, "R", "en", NoteKind.Notification);
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, ChatContext.DirectMessage), Chat(2, ChatContext.ThreadReply)];

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var notes = await (from note in check.MessageNotes
                           join message in check.MessageRefs on note.MessageRefId equals message.Id
                           select new { message.ChatContext, note.Importance }).ToListAsync();
        notes.Single(note => note.ChatContext == ChatContext.DirectMessage).Importance.ShouldBe(2);
        notes.Single(note => note.ChatContext == ChatContext.ThreadReply).Importance.ShouldBe(1);
    }

    private DistillPipeline CreatePipeline(
        ILogger<DistillPipeline>? logger = null, EffectiveDistillSettings? settings = null, IMessageRepository? messages = null,
        bool realModelComponents = false) => new(
        new SourceAccountRepository(_context),
        messages ?? new MessageRepository(_context),
        new LlmUsageRepository(_context),
        _mailReader,
        _chatReader,
        new ChatCursorRepository(_context),
        realModelComponents ? new MessageDistiller() : _distiller,
        realModelComponents ? new BulkRelevanceChecker() : _bulkChecker,
        new MailboxCredentialResolver(
            new SourceAccountRepository(_context),
            _protector,
            Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now),
        _llmFactory,
        new FixedDistillSettingsProvider(settings ?? new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
        logger ?? NullLogger<DistillPipeline>.Instance);

    private SourceAccount NewMailAccount() => new()
    {
        Id = MailAccount, Kind = SourceKind.Imap, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
        ProtectedSecret = _protector.Protect("mailbox-secret"), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
    };

    private SourceAccount NewSlackAccount() => new()
    {
        Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
        Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = _protector.Protect(SlackToken),
        IsEnabled = true, CreatedUtc = Now, ExternalTeamId = "T0TEAM01", ExternalUserId = "U0SELF01",
    };

    private async Task AddSecondSlackAccountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = SecondSlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack two",
            Host = "other.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = _protector.Protect(SecondSlackToken),
            IsEnabled = true, CreatedUtc = Now, ExternalTeamId = "T0TEAM02", ExternalUserId = "U0SELF02",
        });
        await context.SaveChangesAsync();
    }

    private static SourceMessage MailMessage(long uid) => new(
        uid, $"{FakeSourceReader.UidValidity}:{uid}", "Anna", "anna@example.org", $"Subject {uid}", Now, "Body", false, MessagePlatform.Mail);

    private static string Ts(int sequence) => TsPrefix + sequence;

    private static string ExternalId(int sequence) => ChatMessageId.Build(Conversation, Ts(sequence));

    private static SourceMessage Chat(int sequence, ChatContext context, string text = "Hallo Distill", bool isBulk = false) => new(
        0, ExternalId(sequence), "Anna", AnnaId,
        context switch
        {
            ChatContext.DirectMessage => "Anna",
            ChatContext.GroupMessage => string.Empty,
            ChatContext.ThreadReply => ChatSubject.Build("#general", inThread: true),
            _ => "#general",
        },
        Now, text, isBulk, MessagePlatform.Slack, context, [], context == ChatContext.ThreadReply ? ParentTs : null);

    private static async Task SetModeAsync(SourceProcessingMode mode, bool previewEnabled)
    {
        await using var context = TestDatabase.CreateContext();
        (await new SourceAccountRepository(context).SaveProcessingModeAsync(SlackAccount, mode, previewEnabled, true, CancellationToken.None))
            .ShouldBeTrue();
    }

    private static async Task<SourceAccount> ReadAccountAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == id);
    }

    private static async Task<MessageRef> ReadRefAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageRefs.AsNoTracking().SingleAsync(message => message.Id == id);
    }

    private static async Task<MessageRef> SeedWaitingAsync(int sequence, int minutesAgo)
    {
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = ExternalId(sequence), Platform = MessagePlatform.Slack,
            SenderName = "Anna", SenderAddress = AnnaId, Subject = "#general", ReceivedUtc = Now.AddMinutes(-minutesAgo),
            State = ProcessingState.Pending, CreatedUtc = Now, ChatContext = ChatContext.Mention,
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(messageRef);
        await context.SaveChangesAsync();
        return messageRef;
    }

    private static async Task<MessageRef> SeedPendingChatRefAsync(
        int sequence, bool excludedFromAi = false, ProcessingState state = ProcessingState.Pending)
    {
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = ExternalId(sequence), Platform = MessagePlatform.Slack,
            SenderName = "Anna", SenderAddress = AnnaId, Subject = "#general", ReceivedUtc = Now, State = state, CreatedUtc = Now,
            ChatContext = ChatContext.Mention, ExcludedFromAi = excludedFromAi,
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(messageRef);
        await context.SaveChangesAsync();
        return messageRef;
    }
}
