// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class DistillPipelineTests
{
    private const int Budget = 1000;
    private const string TestClientId = "11111111-2222-3333-4444-555555555555";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string RefreshToken = "refresh-token-marker-4e5f";
    private const string RotatedRefreshToken = "rotated-refresh-marker-6a7b";
    private const string MailboxPassword = "mailbox-secret-5d41402a";
    private const string SecondAccessToken = "second-access-marker-7d6e";
    private const int TokenLifetimeSeconds = 3600;
    private const long StoredPosition = 100;
    private const long FolderTop = 41;
    private const string StoredSenderName = "Bulk sender";
    private const string StoredSenderAddress = "news@example.org";
    private const string KeptMessageId = "<kept-marker@example.org>";
    private const string ValidNoteJson =
        """{"topic":"T","gist":"G","expectedAction":null,"deadline":null,"importance":3,"reason":"R","language":"en","kind":"Notification"}""";

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);
    private static readonly NoteListFilter AllNotes = new() { Sort = NoteSort.Received, PageSize = ListPaging.MaxPageSize };
    private static readonly FailedListFilter AllFailed = new() { PageSize = ListPaging.MaxPageSize };
    private static readonly BulkListFilter AllBulk = new() { PageSize = ListPaging.MaxPageSize };
    private static readonly Guid AccountA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AccountB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private DistillDbContext _context = null!;
    private FakeSourceReader _reader = null!;
    private FakeDistiller _distiller = null!;
    private FakeBulkChecker _bulkChecker = null!;
    private FakeLlmProviderFactory _llmFactory = null!;
    private DataProtectionSecretProtector _protector = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private DistillPipeline _pipeline = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _reader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        _bulkChecker = new FakeBulkChecker();
        _llmFactory = new FakeLlmProviderFactory();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();

        _context.SourceAccounts.Add(NewAccount(AccountA, "A", _protector.Protect(MailboxPassword)));
        await _context.SaveChangesAsync();

        _pipeline = CreatePipeline(new MessageRepository(_context), _distiller);
    }

    private DistillPipeline CreatePipeline(
        IMessageRepository messages,
        IMessageDistiller distiller,
        ILogger<DistillPipeline>? logger = null,
        IBulkRelevanceChecker? bulkChecker = null,
        string clientId = TestClientId,
        EffectiveDistillSettings? settings = null) => new(
        new SourceAccountRepository(_context),
        messages,
        new LlmUsageRepository(_context),
        _reader,
        new FakeChatSourceReader(),
        new ChatCursorRepository(_context),
        distiller,
        bulkChecker ?? _bulkChecker,
        new MailboxCredentialResolver(
            new SourceAccountRepository(_context),
            _protector,
            _tokenClient,
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions { ClientId = clientId }),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now),
        _llmFactory,
        new FixedDistillSettingsProvider(settings ?? new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
        logger ?? NullLogger<DistillPipeline>.Instance);

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task A_message_the_distiller_refuses_as_excluded_from_ai_fails_at_once_is_logged_without_content_and_is_not_retried()
    {
        var logs = new LogCapture();
        _reader.MessagesByAccount[AccountA] = [MessageWith(10, "Refused Sender", "refused@example.org", "refused-subject-marker"), Message(11)];
        _distiller.UidsRefusedAsExcluded.Add(10);
        var pipeline = CreatePipeline(new MessageRepository(_context), _distiller, new CapturingLogger<DistillPipeline>(logs));

        var first = await pipeline.RunOnceAsync(CancellationToken.None);
        await pipeline.RunOnceAsync(CancellationToken.None);

        first.Failed.ShouldBe(1);
        first.Distilled.ShouldBe(1);
        _distiller.DistilledUids.Count(uid => uid == 10).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var refused = await check.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:10");
        refused.State.ShouldBe(ProcessingState.Failed);
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == refused.Id)).ShouldBe(0);
        logs.Entries.ShouldContain(entry => entry.IsError && entry.Message.Contains(refused.Id.ToString()));
        string.Join("\n", logs.AllText).ShouldNotContain("refused");
    }

    [Test]
    public async Task A_bulk_message_the_checker_refuses_as_excluded_from_ai_fails_at_once_and_is_not_checked_again()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];
        _bulkChecker.UidsRefusedAsExcluded.Add(10);

        var first = await _pipeline.RunOnceAsync(CancellationToken.None);
        await _pipeline.RunOnceAsync(CancellationToken.None);

        first.Failed.ShouldBe(1);
        _bulkChecker.CheckedUids.ShouldBe([10]);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var refused = await check.MessageRefs.SingleAsync();
        refused.State.ShouldBe(ProcessingState.Failed);
        refused.BulkPreChecked.ShouldBeTrue();
    }

    [Test]
    public async Task A_new_message_becomes_a_note_and_the_mailbox_position_advances()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Distilled);
        var note = await check.MessageNotes.SingleAsync();
        note.MessageRefId.ShouldBe(stored.Id);
        note.Topic.ShouldBe("Topic 10");
        note.ExpiresUtc.ShouldBe(Now.AddDays(PipelineDefaults.NoteRetentionDays));
        var account = await check.SourceAccounts.SingleAsync();
        account.LastSeenUid.ShouldBe(10);
        account.UidValidity.ShouldBe(FakeSourceReader.UidValidity);
        account.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_captured_mail_keeps_its_message_id()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10) with { InternetMessageId = "<capture-marker@example.org>" }];

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).InternetMessageId.ShouldBe("<capture-marker@example.org>");
    }

    [Test]
    public async Task A_mail_keeps_its_message_id_while_attempts_remain_and_drops_it_when_its_last_attempt_fails()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10) with { InternetMessageId = KeptMessageId }];
        _distiller.UidsThatThrow.Add(10);

        for (var pass = 1; pass <= PipelineDefaults.MaxMessageAttempts; pass++)
        {
            await _pipeline.RunOnceAsync(CancellationToken.None);

            var stored = await SingleRefAsync();
            stored.State.ShouldBe(pass < PipelineDefaults.MaxMessageAttempts ? ProcessingState.Pending : ProcessingState.Failed);
            stored.InternetMessageId.ShouldBe(pass < PipelineDefaults.MaxMessageAttempts ? KeptMessageId : null);
        }
    }

    [Test]
    public async Task A_mail_the_distiller_refuses_as_excluded_from_ai_drops_its_message_id()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10) with { InternetMessageId = KeptMessageId }];
        _distiller.UidsRefusedAsExcluded.Add(10);

        await _pipeline.RunOnceAsync(CancellationToken.None);

        var stored = await SingleRefAsync();
        stored.State.ShouldBe(ProcessingState.Failed);
        stored.InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task A_bulk_mail_the_checker_refuses_as_excluded_from_ai_drops_its_message_id()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true) with { InternetMessageId = KeptMessageId }];
        _bulkChecker.UidsRefusedAsExcluded.Add(10);

        await _pipeline.RunOnceAsync(CancellationToken.None);

        var stored = await SingleRefAsync();
        stored.State.ShouldBe(ProcessingState.Failed);
        stored.InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task A_bulk_mail_the_precheck_finds_not_relevant_drops_its_message_id()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true) with { InternetMessageId = KeptMessageId }];

        await _pipeline.RunOnceAsync(CancellationToken.None);

        var stored = await SingleRefAsync();
        (stored.State, stored.BulkPreChecked).ShouldBe((ProcessingState.Bulk, true));
        stored.InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task A_bulk_mail_stored_unchecked_keeps_its_message_id_because_a_recheck_can_still_make_it_a_note()
    {
        _llmFactory.Configured = false;
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true) with { InternetMessageId = KeptMessageId }];

        await _pipeline.RunOnceAsync(CancellationToken.None);

        var stored = await SingleRefAsync();
        (stored.State, stored.BulkPreChecked).ShouldBe((ProcessingState.Bulk, false));
        stored.InternetMessageId.ShouldBe(KeptMessageId);
    }

    [Test]
    public async Task A_stored_bulk_mail_the_recheck_rejects_drops_its_message_id()
    {
        await StoreUncheckedBulkAsync(AccountA, 5, internetMessageId: KeptMessageId);

        await _pipeline.RunOnceAsync(CancellationToken.None);

        var stored = await SingleRefAsync();
        (stored.State, stored.BulkPreChecked).ShouldBe((ProcessingState.Bulk, true));
        stored.InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task A_stored_bulk_mail_whose_recheck_is_given_up_drops_its_message_id_only_at_the_last_try()
    {
        await StoreUncheckedBulkAsync(AccountA, 5, internetMessageId: KeptMessageId);
        _bulkChecker.UidsWithoutAnswer.Add(5);

        for (var pass = 1; pass <= BulkCheckDefaults.MaxCheckTries; pass++)
        {
            await _pipeline.RunOnceAsync(CancellationToken.None);

            (await SingleRefAsync()).InternetMessageId.ShouldBe(pass < BulkCheckDefaults.MaxCheckTries ? KeptMessageId : null);
        }
    }

    [Test]
    public async Task A_relevant_stored_bulk_mail_that_is_gone_from_the_mailbox_drops_its_message_id()
    {
        await StoreUncheckedBulkAsync(AccountA, 5, internetMessageId: KeptMessageId);
        _bulkChecker.RelevantUids.Add(5);

        await _pipeline.RunOnceAsync(CancellationToken.None);

        var stored = await SingleRefAsync();
        (stored.State, stored.BulkPreChecked, stored.BulkPromoted).ShouldBe((ProcessingState.Bulk, true, false));
        stored.InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task A_relevant_stored_bulk_mail_that_becomes_a_note_keeps_its_message_id()
    {
        await StoreUncheckedBulkAsync(AccountA, 5, internetMessageId: KeptMessageId);
        _bulkChecker.RelevantUids.Add(5);
        _reader.MessagesByAccount[AccountA] = [Message(5, isBulk: true)];

        await _pipeline.RunOnceAsync(CancellationToken.None);

        var stored = await SingleRefAsync();
        stored.State.ShouldBe(ProcessingState.Distilled);
        stored.InternetMessageId.ShouldBe(KeptMessageId);
    }

    [TestCase("not an id")]
    [TestCase("<line@one>\r\nBcc: x@example.org")]
    [TestCase("nul\0byte@example.org")]
    public async Task A_malformed_message_id_from_a_reader_is_not_stored_and_does_not_stop_the_mail(string malformed)
    {
        _reader.MessagesByAccount[AccountA] = [Message(10) with { InternetMessageId = malformed }];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task An_over_long_message_id_from_a_reader_is_not_stored_and_does_not_stop_the_mail()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10) with { InternetMessageId = $"<{new string('a', 400)}@example.org>" }];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).InternetMessageId.ShouldBeNull();
    }

    [TestCase(NoteKind.Request, 1, 3)]
    [TestCase(NoteKind.Reply, 2, 3)]
    [TestCase(NoteKind.Request, 4, 4)]
    [TestCase(NoteKind.Notification, 1, 1)]
    public async Task The_kind_is_stored_and_a_request_or_reply_is_raised_to_the_importance_floor(NoteKind kind, int modelImportance, int storedImportance)
    {
        _distiller.NoteFactory = _ => new DistilledNote("T", "G", null, null, modelImportance, "Because", "en", kind);
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.SingleAsync();
        note.Kind.ShouldBe(kind);
        note.Importance.ShouldBe(storedImportance);
        note.Reason.ShouldBe("Because");
    }

    [Test]
    public async Task The_notes_list_returns_the_kind_of_each_note()
    {
        _distiller.NoteFactory = message => new DistilledNote(
            "T", "G", null, null, 3, "R", "en", message.Uid == 10 ? NoteKind.Reply : NoteKind.Request);
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];
        await _pipeline.RunOnceAsync(CancellationToken.None);

        var notes = (await new MessageRepository(_context).ListNotesAsync(AllNotes, CancellationToken.None)).Items;

        notes.Select(note => note.Kind).Order().ShouldBe([NoteKind.Request, NoteKind.Reply]);
    }

    [Test]
    public async Task A_bulk_message_the_precheck_rejects_is_stored_without_a_distiller_call()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Bulk.ShouldBe(1);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).State.ShouldBe(ProcessingState.Bulk);
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(10);
    }

    [Test]
    public async Task An_empty_first_run_stores_the_top_of_the_folder_as_the_position()
    {
        _reader.FolderTopUid = FolderTop;

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var account = await check.SourceAccounts.SingleAsync();
        account.LastSeenUid.ShouldBe(FolderTop);
        account.UidValidity.ShouldBe(FakeSourceReader.UidValidity);
    }

    [Test]
    public async Task A_mail_that_arrived_after_an_empty_first_run_is_read_by_uid_even_when_it_left_the_first_read_window()
    {
        _reader.FolderTopUid = FolderTop;
        await _pipeline.RunOnceAsync(CancellationToken.None);
        _reader.MessagesByAccount[AccountA] = [Message(FolderTop + 1)];
        _reader.OutsideFirstReadWindowUids.Add(FolderTop + 1);
        _reader.FolderTopUid = FolderTop + 1;

        var second = await _pipeline.RunOnceAsync(CancellationToken.None);

        _reader.ReceivedCursors.ShouldBe([null, FolderTop]);
        second.Distilled.ShouldBe(1);
        _distiller.DistilledUids.ShouldBe([FolderTop + 1]);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(FolderTop + 1);
    }

    [Test]
    public async Task An_empty_first_run_on_an_empty_folder_stores_position_zero()
    {
        _reader.FolderTopUid = 0;

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(0);
    }

    [Test]
    public async Task An_empty_first_run_without_a_known_top_keeps_no_position()
    {
        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task A_new_uid_validity_with_an_empty_window_stores_the_new_validity_with_the_top()
    {
        await _context.SourceAccounts.Where(account => account.Id == AccountA).ExecuteUpdateAsync(setters => setters
            .SetProperty(account => account.UidValidity, FakeSourceReader.UidValidity - 1)
            .SetProperty(account => account.LastSeenUid, StoredPosition));
        _reader.FolderTopUid = FolderTop;

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var account = await check.SourceAccounts.SingleAsync();
        account.UidValidity.ShouldBe(FakeSourceReader.UidValidity);
        account.LastSeenUid.ShouldBe(FolderTop);
    }

    [Test]
    public async Task A_stored_position_is_not_moved_to_the_top_by_an_empty_run()
    {
        await _context.SourceAccounts.Where(account => account.Id == AccountA).ExecuteUpdateAsync(setters => setters
            .SetProperty(account => account.UidValidity, FakeSourceReader.UidValidity)
            .SetProperty(account => account.LastSeenUid, StoredPosition));
        _reader.FolderTopUid = StoredPosition + FolderTop;

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(StoredPosition);
    }

    [Test]
    public async Task Read_messages_set_the_position_to_the_highest_processed_uid_never_to_the_top()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];
        _reader.FolderTopUid = FolderTop;

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(11);
    }

    [Test]
    public async Task A_blocked_first_message_keeps_the_position_empty_although_the_top_is_known()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];
        _reader.FolderTopUid = FolderTop;
        _distiller.UidsWithoutNote.Add(10);

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task Messages_waiting_for_a_model_keep_the_position_empty_although_the_top_is_known()
    {
        _llmFactory.Configured = false;
        _reader.MessagesByAccount[AccountA] = [Message(10)];
        _reader.FolderTopUid = FolderTop;

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task An_unreadable_first_message_keeps_the_position_empty_although_the_top_is_known()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10)];
        _reader.UnreadableUids.Add(10);
        _reader.FolderTopUid = FolderTop;

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task A_second_run_does_not_process_a_message_twice()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        await _pipeline.RunOnceAsync(CancellationToken.None);
        var second = await _pipeline.RunOnceAsync(CancellationToken.None);

        second.Fetched.ShouldBe(0);
        _distiller.DistilledUids.ShouldBe([10]);
    }

    [Test]
    public async Task A_message_without_a_note_is_not_passed_and_blocks_later_messages_until_it_is_retried()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];
        _distiller.UidsWithoutNote.Add(10);

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Deferred.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        _distiller.DistilledUids.ShouldBe([10]);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Pending);
        stored.Attempts.ShouldBe(1);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task After_the_last_attempt_a_message_is_marked_failed_and_the_next_one_is_processed()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];
        _distiller.UidsThatThrow.Add(10);

        for (var pass = 0; pass < PipelineDefaults.MaxMessageAttempts; pass++)
        {
            await _pipeline.RunOnceAsync(CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var states = await check.MessageRefs.OrderBy(message => message.ExternalId)
            .Select(message => message.State).ToListAsync();
        states.ShouldBe([ProcessingState.Failed, ProcessingState.Distilled]);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(11);
    }

    [Test]
    public async Task A_failing_account_does_not_stop_the_next_account()
    {
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", _protector.Protect("secret")));
        await _context.SaveChangesAsync();
        _reader.FailingAccounts.Add(AccountA);
        _reader.MessagesByAccount[AccountB] = [Message(5)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var a = await check.SourceAccounts.SingleAsync(account => account.Id == AccountA);
        a.LastError.ShouldBe(nameof(IOException));
        a.LastSeenUid.ShouldBeNull();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.LastError.ShouldBeNull();
        b.LastSeenUid.ShouldBe(5);
    }

    [Test]
    public async Task When_the_daily_budget_is_used_up_no_llm_call_is_made_and_the_message_waits()
    {
        _context.LlmUsageDays.Add(new LlmUsageDay { Day = DateOnly.FromDateTime(Now), InputTokens = Budget });
        await _context.SaveChangesAsync();
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.SkippedForBudget.ShouldBe(1);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).State.ShouldBe(ProcessingState.Pending);
        (await check.MessageRefs.SingleAsync()).Attempts.ShouldBe(0);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task The_note_language_of_the_settings_is_handed_to_the_distiller_for_every_message()
    {
        const string language = "de";
        var pipeline = CreatePipeline(new MessageRepository(_context), _distiller, settings: new EffectiveDistillSettings(language, Budget, StartGreetingMode.Model));
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11), Message(12)];

        await pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.Languages.Count.ShouldBe(3);
        _distiller.Languages.ShouldAllBe(distilledLanguage => distilledLanguage == language);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_switch_of_the_briefing_sentence_is_handed_to_the_distiller(bool sentence)
    {
        var pipeline = CreatePipeline(
            new MessageRepository(_context), _distiller,
            settings: new EffectiveDistillSettings("de", Budget, StartGreetingMode.Model, BriefingSentence: sentence));
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];

        await pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.BriefingSentences.ShouldBe([sentence, sentence]);
    }

    [Test]
    public async Task The_briefing_sentence_of_a_distilled_note_is_stored_with_it_and_cleaned_like_the_topic()
    {
        _distiller.NoteFactory = _ => new DistilledNote("T", "G", null, null, 3, "R", "en", NoteKind.Request, "Anna\0 asks about Friday.");
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        (await _pipeline.RunOnceAsync(CancellationToken.None)).Distilled.ShouldBe(1);

        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.SingleAsync()).Briefing.ShouldBe("Anna asks about Friday.");
    }

    [Test]
    public async Task A_daily_budget_of_zero_allows_no_llm_call_at_all_neither_distilling_nor_the_bulk_pre_check()
    {
        var pipeline = CreatePipeline(
            new MessageRepository(_context), _distiller, settings: new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 0, StartGreetingMode.Model));
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true), Message(11)];

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        result.SkippedForBudget.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        result.Bulk.ShouldBe(1);
        result.BulkUnchecked.ShouldBe(1);
        _distiller.DistilledUids.ShouldBeEmpty();
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var waiting = await check.MessageRefs.SingleAsync(messageRef => messageRef.ExternalId == $"{FakeSourceReader.UidValidity}:11");
        waiting.State.ShouldBe(ProcessingState.Pending);
        waiting.Attempts.ShouldBe(0);
    }

    [Test]
    public async Task Without_a_configured_llm_bulk_mail_is_handled_and_other_mail_waits_without_using_an_attempt()
    {
        _llmFactory.Configured = false;
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true), Message(11), Message(12)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Bulk.ShouldBe(1);
        result.SkippedNoLlm.ShouldBe(1);
        result.Deferred.ShouldBe(0);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(2);
        var waiting = await check.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:11");
        waiting.State.ShouldBe(ProcessingState.Pending);
        waiting.Attempts.ShouldBe(0);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(10);
    }

    [Test]
    public async Task The_default_model_is_resolved_once_per_pass_and_handed_to_the_distiller()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];

        await _pipeline.RunOnceAsync(CancellationToken.None);

        _llmFactory.ResolveCount.ShouldBe(1);
        _distiller.ApiModelIds.ShouldBe([FakeLlmProviderFactory.ApiModelId, FakeLlmProviderFactory.ApiModelId]);
    }

    [Test]
    public async Task Token_use_is_counted_for_the_day()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(2 * FakeDistiller.TokensPerCall);
    }

    [Test]
    public async Task An_unreadable_message_gets_a_failed_attempt_and_the_messages_behind_it_are_not_fetched()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11), Message(12)];
        _reader.UnreadableUids.Add(11);

        await _pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.DistilledUids.ShouldBe([10]);
        _reader.FetchedUids.ShouldBe([10]);
        await using var check = TestDatabase.CreateContext();
        var unreadable = await check.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:11");
        unreadable.State.ShouldBe(ProcessingState.Pending);
        unreadable.Attempts.ShouldBe(1);
        unreadable.Platform.ShouldBe(MessagePlatform.Mail);
        unreadable.SenderName.ShouldBeEmpty();
        unreadable.SenderAddress.ShouldBeEmpty();
        unreadable.Subject.ShouldBeEmpty();
        unreadable.ReceivedUtc.ShouldBe(Now);
        (await check.MessageRefs.CountAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:12")).ShouldBe(0);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(10);
    }

    [Test]
    public async Task An_unreadable_message_is_marked_failed_after_the_last_attempt_and_the_mailbox_moves_on()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11), Message(12)];
        _reader.UnreadableUids.Add(11);

        for (var pass = 0; pass < PipelineDefaults.MaxMessageAttempts; pass++)
        {
            await _pipeline.RunOnceAsync(CancellationToken.None);
        }

        _distiller.DistilledUids.ShouldBe([10]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:11"))
            .State.ShouldBe(ProcessingState.Failed);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(11);

        await _pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.DistilledUids.ShouldBe([10, 12]);
        await using var after = TestDatabase.CreateContext();
        (await after.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(12);
    }

    [Test]
    public async Task An_unreadable_message_is_not_touched_while_an_earlier_message_is_still_waiting()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11), Message(12)];
        _reader.UnreadableUids.Add(11);
        _distiller.UidsWithoutNote.Add(10);

        await _pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.ExternalId.ShouldBe($"{FakeSourceReader.UidValidity}:10");
        stored.Attempts.ShouldBe(1);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task A_message_with_a_nul_character_in_its_header_fields_is_stored_and_distilled()
    {
        _reader.MessagesByAccount[AccountA] = [MessageWith(10, "An\0na", "anna@exa\0mple.org", "Offer\0 for the roof")];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Distilled);
        stored.SenderName.ShouldBe("Anna");
        stored.SenderAddress.ShouldBe("anna@example.org");
        stored.Subject.ShouldBe("Offer for the roof");
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(10);
        (await check.SourceAccounts.SingleAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_subject_cut_in_the_middle_of_an_emoji_is_stored_without_a_broken_character()
    {
        const string Emoji = "\U0001F600";
        var subject = new string('s', FieldLimits.SubjectLength - 1) + Emoji + "tail";
        _reader.MessagesByAccount[AccountA] = [MessageWith(10, "Anna", "anna@example.org", subject)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var stored = (await check.MessageRefs.SingleAsync()).Subject;
        stored.Length.ShouldBeLessThanOrEqualTo(FieldLimits.SubjectLength);
        stored.ShouldBe(new string('s', FieldLimits.SubjectLength - 1));
    }

    [Test]
    public async Task A_note_with_nul_characters_in_its_fields_is_stored_without_them()
    {
        _distiller.NoteFactory = _ => new DistilledNote("To\0pic", "Gi\0st", "Ac\0tion", null, 3, "Rea\0son", "e\0n", NoteKind.Notification);
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.SingleAsync();
        note.Topic.ShouldBe("Topic");
        note.Gist.ShouldBe("Gist");
        note.ExpectedAction.ShouldBe("Action");
        note.Reason.ShouldBe("Reason");
        note.Language.ShouldBe("en");
    }

    [Test]
    public async Task A_reference_that_cannot_be_stored_stops_only_its_own_account_and_the_next_account_is_processed()
    {
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", _protector.Protect("secret")));
        await _context.SaveChangesAsync();
        _reader.MessagesByAccount[AccountA] = [Message(10)];
        _reader.MessagesByAccount[AccountB] = [Message(5)];
        var pipeline = CreatePipeline(
            new FailOnceMessageRepository(new MessageRepository(_context), FailOnceMessageRepository.Target.FirstRefAdd), _distiller);

        var first = await pipeline.RunOnceAsync(CancellationToken.None);

        first.Distilled.ShouldBe(1);
        await using (var check = TestDatabase.CreateContext())
        {
            var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
            b.LastSeenUid.ShouldBe(5);
            b.LastError.ShouldBeNull();
            (await check.SourceAccounts.SingleAsync(account => account.Id == AccountA)).LastSeenUid.ShouldBeNull();
        }

        var second = await pipeline.RunOnceAsync(CancellationToken.None);

        second.Distilled.ShouldBe(1);
        await using var after = TestDatabase.CreateContext();
        (await after.SourceAccounts.SingleAsync(account => account.Id == AccountA)).LastSeenUid.ShouldBe(10);
    }

    [Test]
    public async Task A_note_that_cannot_be_stored_counts_a_failed_attempt_and_the_next_account_is_processed()
    {
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", _protector.Protect("secret")));
        await _context.SaveChangesAsync();
        _reader.MessagesByAccount[AccountA] = [Message(10)];
        _reader.MessagesByAccount[AccountB] = [Message(5)];
        var pipeline = CreatePipeline(
            new FailOnceMessageRepository(new MessageRepository(_context), FailOnceMessageRepository.Target.FirstNoteSave), _distiller);

        var first = await pipeline.RunOnceAsync(CancellationToken.None);

        first.Distilled.ShouldBe(1);
        first.Deferred.ShouldBe(1);
        await using (var check = TestDatabase.CreateContext())
        {
            var failedRef = await check.MessageRefs.SingleAsync(message => message.SourceAccountId == AccountA);
            failedRef.State.ShouldBe(ProcessingState.Pending);
            failedRef.Attempts.ShouldBe(1);
            (await check.MessageNotes.CountAsync()).ShouldBe(1);
            (await check.SourceAccounts.SingleAsync(account => account.Id == AccountB)).LastSeenUid.ShouldBe(5);
        }

        var second = await pipeline.RunOnceAsync(CancellationToken.None);

        second.Distilled.ShouldBe(1);
        await using var after = TestDatabase.CreateContext();
        (await after.MessageRefs.SingleAsync(message => message.SourceAccountId == AccountA)).State.ShouldBe(ProcessingState.Distilled);
    }

    [Test]
    public async Task An_unusable_provider_uses_no_attempt_stops_llm_work_for_the_pass_and_still_stores_bulk_mail()
    {
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", _protector.Protect("secret")));
        await _context.SaveChangesAsync();
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Success = false, Error = "401", Usage = new LLMUsage { InputTokens = 30 } });
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(5, isBulk: true), Message(10), Message(11, isBulk: true), Message(12)];
        _reader.MessagesByAccount[AccountB] = [Message(7, isBulk: true), Message(8)];
        var pipeline = CreatePipeline(new MessageRepository(_context), NewDistiller(), bulkChecker: new BulkRelevanceChecker());

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        await provider.Received(1).ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>());
        result.LlmUnavailable.ShouldBe(3);
        result.Bulk.ShouldBe(3);
        result.Deferred.ShouldBe(0);
        result.Failed.ShouldBe(0);
        result.Distilled.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        var waiting = await check.MessageRefs.Where(message => message.State == ProcessingState.Pending).ToListAsync();
        waiting.Select(message => message.Attempts).ShouldAllBe(attempts => attempts == 0);
        waiting.Count.ShouldBe(3);
        (await check.MessageRefs.CountAsync(message => message.State == ProcessingState.Bulk)).ShouldBe(3);
        (await check.SourceAccounts.SingleAsync(account => account.Id == AccountA)).LastSeenUid.ShouldBe(5);
        (await check.SourceAccounts.SingleAsync(account => account.Id == AccountB)).LastSeenUid.ShouldBe(7);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(30);
    }

    [Test]
    public async Task A_transport_failure_of_the_provider_is_handled_like_an_unusable_provider()
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<LLMProviderResponse>>(_ => throw new HttpRequestException("unreachable"));
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];
        var pipeline = CreatePipeline(new MessageRepository(_context), NewDistiller());

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        await provider.Received(1).ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>());
        result.LlmUnavailable.ShouldBe(2);
        result.Deferred.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.OrderBy(message => message.ExternalId).Select(message => message.Attempts).ToListAsync()).ShouldBe([0, 0]);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task An_invalid_note_after_the_retry_still_counts_an_attempt()
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Content = "not json" });
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(10)];
        var pipeline = CreatePipeline(new MessageRepository(_context), NewDistiller());

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        await provider.Received(DistillerDefaults.MaxAttempts).ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>());
        result.Deferred.ShouldBe(1);
        result.LlmUnavailable.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).Attempts.ShouldBe(1);
    }

    [Test]
    public async Task No_log_entry_carries_the_message_of_an_exception_from_the_reader_or_the_distiller()
    {
        const string ReaderSecret = "READER-SERVER-REPLY-3f9a";
        const string DistillerSecret = "DISTILLER-SERVER-REPLY-7c1e";
        var logs = new LogCapture();
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", _protector.Protect("secret")));
        await _context.SaveChangesAsync();
        _reader.FailingAccounts.Add(AccountA);
        _reader.FailureMessage = ReaderSecret;
        _reader.MessagesByAccount[AccountB] = [Message(5), Message(6)];
        _distiller.UidsThatThrow.Add(5);
        _distiller.FailureMessage = DistillerSecret;
        var pipeline = CreatePipeline(new MessageRepository(_context), _distiller, new CapturingLogger<DistillPipeline>(logs));

        await pipeline.RunOnceAsync(CancellationToken.None);

        logs.Messages.ShouldNotBeEmpty();
        string.Join("\n", logs.AllText).ShouldNotContain(ReaderSecret);
        string.Join("\n", logs.AllText).ShouldNotContain(DistillerSecret);
        logs.Exceptions.ShouldBeEmpty();
        string.Join("\n", logs.Messages).ShouldContain(nameof(IOException));
        string.Join("\n", logs.Messages).ShouldContain(nameof(HttpRequestException));
    }

    [Test]
    public async Task A_message_the_provider_rejects_while_the_probe_succeeds_counts_an_attempt_and_other_accounts_continue()
    {
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", _protector.Protect("secret")));
        await _context.SaveChangesAsync();
        var provider = ProviderRejectingSubject("Subject 10", probePasses: true);
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(10)];
        _reader.MessagesByAccount[AccountB] = [Message(5)];
        var pipeline = CreatePipeline(new MessageRepository(_context), NewDistiller());

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        result.Deferred.ShouldBe(1);
        result.Distilled.ShouldBe(1);
        result.LlmUnavailable.ShouldBe(0);
        await provider.Received(1).TestModelAsync(FakeLlmProviderFactory.ApiModelId, Arg.Any<string?>());
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.SourceAccountId == AccountA)).Attempts.ShouldBe(1);
        (await check.SourceAccounts.SingleAsync(account => account.Id == AccountB)).LastSeenUid.ShouldBe(5);
    }

    [Test]
    public async Task A_message_the_provider_keeps_rejecting_becomes_failed_after_three_passes_and_is_listed()
    {
        var provider = ProviderRejectingSubject("Subject 10", probePasses: true);
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];
        var repository = new MessageRepository(_context);
        var pipeline = CreatePipeline(repository, NewDistiller());

        for (var pass = 0; pass < PipelineDefaults.MaxMessageAttempts; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        var failed = (await repository.ListFailedAsync(AllFailed, CancellationToken.None)).Items;
        failed.Select(item => item.Subject).ShouldBe(["Subject 10"]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:11")).State.ShouldBe(ProcessingState.Distilled);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(11);
    }

    [Test]
    public async Task A_provider_error_with_a_failing_probe_is_still_an_unavailable_provider()
    {
        var provider = ProviderRejectingSubject("Subject", probePasses: false);
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(10), Message(11)];
        var pipeline = CreatePipeline(new MessageRepository(_context), NewDistiller());

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        result.LlmUnavailable.ShouldBe(2);
        result.Deferred.ShouldBe(0);
        await provider.Received(1).TestModelAsync(FakeLlmProviderFactory.ApiModelId, Arg.Any<string?>());
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.OrderBy(message => message.ExternalId).Select(message => message.Attempts).ToListAsync()).ShouldBe([0, 0]);
    }

    [Test]
    public async Task A_transport_failure_with_a_succeeding_probe_counts_an_attempt()
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<LLMProviderResponse>>(_ => throw new HttpRequestException("timeout"));
        provider.TestModelAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(new LLMModelTestResult("m", "m", true, null, 1));
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(10)];
        var pipeline = CreatePipeline(new MessageRepository(_context), NewDistiller());

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        result.Deferred.ShouldBe(1);
        result.LlmUnavailable.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).Attempts.ShouldBe(1);
    }

    [Test]
    public async Task A_bulk_message_the_precheck_finds_relevant_becomes_a_note_and_both_calls_are_counted_as_tokens()
    {
        _bulkChecker.RelevantUids.Add(10);
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkPromoted.ShouldBe(1);
        result.Distilled.ShouldBe(1);
        result.Bulk.ShouldBe(0);
        result.BulkUnchecked.ShouldBe(0);
        _distiller.DistilledUids.ShouldBe([10]);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Distilled);
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(10);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(FakeBulkChecker.TokensPerCall + FakeDistiller.TokensPerCall);
    }

    [Test]
    public async Task A_bulk_message_the_precheck_finds_not_relevant_is_stored_as_checked_bulk_without_a_distiller_call()
    {
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Bulk.ShouldBe(1);
        result.BulkPromoted.ShouldBe(0);
        result.BulkUnchecked.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBe([10]);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Bulk);
        stored.BulkPreChecked.ShouldBeTrue();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(FakeBulkChecker.TokensPerCall);
    }

    [Test]
    public async Task Without_a_usable_llm_a_bulk_message_is_stored_unchecked_and_the_mailbox_advances()
    {
        _llmFactory.Configured = false;
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        AssertStoredUnchecked(result);
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(10);
    }

    [Test]
    public async Task With_the_daily_budget_used_up_a_bulk_message_is_stored_unchecked_without_a_check()
    {
        _context.LlmUsageDays.Add(new LlmUsageDay { Day = DateOnly.FromDateTime(Now), InputTokens = Budget });
        await _context.SaveChangesAsync();
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        AssertStoredUnchecked(result);
        result.SkippedForBudget.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(10);
    }

    [Test]
    public async Task An_unavailable_provider_in_the_precheck_stores_the_message_unchecked_counts_the_tokens_and_stops_llm_work_for_the_pass()
    {
        _bulkChecker.UidsWithUnavailableProvider.Add(10);
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true), Message(11), Message(12, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Bulk.ShouldBe(2);
        result.BulkUnchecked.ShouldBe(2);
        result.LlmUnavailable.ShouldBe(1);
        result.Deferred.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBe([10]);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync(message => message.State == ProcessingState.Bulk && !message.BulkPreChecked)).ShouldBe(2);
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:11")).Attempts.ShouldBe(0);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(10);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(FakeBulkChecker.TokensPerCall);
    }

    [Test]
    public async Task An_invalid_precheck_answer_stores_the_message_unchecked_without_using_an_attempt_and_the_next_bulk_message_is_still_checked()
    {
        _bulkChecker.UidsWithoutAnswer.Add(10);
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true), Message(11, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Bulk.ShouldBe(2);
        result.BulkUnchecked.ShouldBe(1);
        _bulkChecker.CheckedUids.ShouldBe([10, 11]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.OrderBy(message => message.ExternalId).Select(message => message.BulkPreChecked).ToListAsync()).ShouldBe([false, true]);
        (await check.MessageRefs.Select(message => message.Attempts).ToListAsync()).ShouldAllBe(attempts => attempts == 0);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(11);
    }

    [Test]
    public async Task A_failing_precheck_never_blocks_the_mailbox_and_its_exception_text_is_not_logged()
    {
        const string CheckerSecret = "CHECKER-FAILURE-TEXT-5d2b";
        var logs = new LogCapture();
        _bulkChecker.UidsThatThrow.Add(10);
        _bulkChecker.FailureMessage = CheckerSecret;
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true), Message(11)];
        var pipeline = CreatePipeline(new MessageRepository(_context), _distiller, new CapturingLogger<DistillPipeline>(logs));

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        result.Bulk.ShouldBe(1);
        result.BulkUnchecked.ShouldBe(1);
        result.Distilled.ShouldBe(1);
        string.Join("\n", logs.AllText).ShouldNotContain(CheckerSecret);
        logs.Exceptions.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:10")).Attempts.ShouldBe(0);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(11);
    }

    [Test]
    public async Task A_promoted_message_whose_distillation_fails_is_handled_like_any_other_message()
    {
        _bulkChecker.RelevantUids.Add(10);
        _distiller.UidsWithoutNote.Add(10);
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkPromoted.ShouldBe(1);
        result.Deferred.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Pending);
        stored.Attempts.ShouldBe(1);
    }

    [Test]
    public async Task With_the_real_checker_a_relevant_bulk_message_becomes_a_note_through_two_provider_calls()
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
            new LLMProviderResponse { Content = call.Arg<LLMProviderRequest>().SystemPrompt.Contains("deservesFullLook") ? """{"deservesFullLook":true}""" : ValidNoteJson });
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];
        var pipeline = CreatePipeline(new MessageRepository(_context), NewDistiller(), bulkChecker: new BulkRelevanceChecker());

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        await provider.Received(2).ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>());
        result.BulkPromoted.ShouldBe(1);
        result.Distilled.ShouldBe(1);
    }

    [Test]
    public async Task With_the_real_checker_an_unusable_provider_stores_bulk_mail_unchecked_and_uses_no_attempt()
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Success = false, Error = "401", Usage = new LLMUsage { InputTokens = 30 } });
        provider.TestModelAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(new LLMModelTestResult("m", "m", false, "down", 1));
        _llmFactory.Provider = provider;
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true), Message(11, isBulk: true)];
        var pipeline = CreatePipeline(new MessageRepository(_context), NewDistiller(), bulkChecker: new BulkRelevanceChecker());

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        await provider.Received(1).ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>());
        result.Bulk.ShouldBe(2);
        result.BulkUnchecked.ShouldBe(2);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.Select(message => message.Attempts).ToListAsync()).ShouldAllBe(attempts => attempts == 0);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(11);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(30);
    }

    [Test]
    public async Task A_password_account_is_read_with_its_decrypted_password()
    {
        await _pipeline.RunOnceAsync(CancellationToken.None);

        var credential = _reader.ReceivedCredentials.Single();
        credential.IsAccessToken.ShouldBeFalse();
        credential.Secret.ShouldBe(MailboxPassword);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_microsoft_account_is_read_with_a_fresh_access_token_and_a_rotated_refresh_token_is_stored()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        await _context.SaveChangesAsync();
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RotatedRefreshToken)));
        _reader.MessagesByAccount[AccountB] = [Message(10)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        _reader.ReadAccountIds.ShouldBe([AccountA, AccountB]);
        _reader.ReceivedCredentials[1].IsAccessToken.ShouldBeTrue();
        _reader.ReceivedCredentials[1].Secret.ShouldBe(AccessToken);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(RotatedRefreshToken);
        stored.LastError.ShouldBeNull();
        stored.LastSeenUid.ShouldBe(10);
    }

    [Test]
    public async Task A_rejected_refresh_marks_the_account_skips_it_uses_no_attempt_and_the_next_pass_does_not_ask_microsoft_again()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        _context.MessageRefs.Add(PendingRef(AccountB, 3, attempts: 1));
        await _context.SaveChangesAsync();
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected));
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        var first = await _pipeline.RunOnceAsync(CancellationToken.None);
        await _pipeline.RunOnceAsync(CancellationToken.None);

        first.Distilled.ShouldBe(1);
        first.Deferred.ShouldBe(0);
        first.Failed.ShouldBe(0);
        _reader.ReadAccountIds.ShouldBe([AccountA, AccountA]);
        await _tokenClient.Received(1).RefreshAsync(RefreshToken, Arg.Any<CancellationToken>());
        await using var check = TestDatabase.CreateContext();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.NeedsSignIn.ShouldBeTrue();
        b.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        _protector.Unprotect(b.ProtectedSecret).ShouldBe(RefreshToken);
        (await check.MessageRefs.SingleAsync(message => message.SourceAccountId == AccountB)).Attempts.ShouldBe(1);
    }

    [Test]
    public async Task An_unreachable_microsoft_is_recorded_without_asking_for_a_new_sign_in_and_uses_no_attempt()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        _context.MessageRefs.Add(PendingRef(AccountB, 3, attempts: 1));
        await _context.SaveChangesAsync();
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed));

        await _pipeline.RunOnceAsync(CancellationToken.None);

        _reader.ReadAccountIds.ShouldBe([AccountA]);
        await using var check = TestDatabase.CreateContext();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.NeedsSignIn.ShouldBeFalse();
        b.LastError.ShouldBe(SourceAccountErrors.SignInServiceUnreachable);
        _protector.Unprotect(b.ProtectedSecret).ShouldBe(RefreshToken);
        (await check.MessageRefs.SingleAsync(message => message.SourceAccountId == AccountB)).Attempts.ShouldBe(1);
    }

    [Test]
    public async Task An_application_microsoft_rejects_is_recorded_as_such_without_asking_for_a_new_sign_in()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        await _context.SaveChangesAsync();
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.ClientRejected));

        await _pipeline.RunOnceAsync(CancellationToken.None);

        _reader.ReadAccountIds.ShouldBe([AccountA]);
        await using var check = TestDatabase.CreateContext();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.NeedsSignIn.ShouldBeFalse();
        b.LastError.ShouldBe(SourceAccountErrors.SignInAppRejected);
        _protector.Unprotect(b.ProtectedSecret).ShouldBe(RefreshToken);
    }

    [Test]
    public async Task A_microsoft_account_without_a_configured_sign_in_is_recorded_and_microsoft_is_not_asked()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        await _context.SaveChangesAsync();

        await CreatePipeline(new MessageRepository(_context), _distiller, clientId: string.Empty).RunOnceAsync(CancellationToken.None);

        _reader.ReadAccountIds.ShouldBe([AccountA]);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync(account => account.Id == AccountB)).LastError.ShouldBe(SourceAccountErrors.SignInNotConfigured);
    }

    [Test]
    public async Task A_password_that_cannot_be_decrypted_is_recorded_as_a_cryptographic_error_and_the_other_account_is_read()
    {
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", "not-a-protected-value"));
        await _context.SaveChangesAsync();
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        _reader.ReadAccountIds.ShouldBe([AccountA]);
        await using var check = TestDatabase.CreateContext();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.LastError.ShouldBe(nameof(CryptographicException));
        b.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task A_refresh_token_that_cannot_be_decrypted_asks_for_a_new_sign_in_and_the_other_account_is_read()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", "not-a-protected-value"));
        await _context.SaveChangesAsync();
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        _reader.ReadAccountIds.ShouldBe([AccountA]);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        await using var check = TestDatabase.CreateContext();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        b.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task No_log_entry_of_a_pass_with_microsoft_accounts_carries_a_token_or_a_password()
    {
        var logs = new LogCapture();
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        _context.SourceAccounts.Add(MicrosoftAccount(Guid.NewGuid(), "C", _protector.Protect(RotatedRefreshToken)));
        await _context.SaveChangesAsync();
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RotatedRefreshToken)));
        _tokenClient.RefreshAsync(RotatedRefreshToken, Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected));
        _reader.FailingAccounts.Add(AccountB);
        var pipeline = CreatePipeline(new MessageRepository(_context), _distiller, new CapturingLogger<DistillPipeline>(logs));

        await pipeline.RunOnceAsync(CancellationToken.None);

        logs.Messages.ShouldNotBeEmpty();
        var logged = string.Join("\n", logs.AllText);
        foreach (var secret in new[] { AccessToken, RefreshToken, RotatedRefreshToken, MailboxPassword, _reader.FailureMessage })
        {
            logged.ShouldNotContain(secret);
        }
    }

    [Test]
    public async Task A_cached_access_token_the_mail_server_rejects_is_replaced_once_and_the_mailbox_is_read()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        await _context.SaveChangesAsync();
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(
            MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, null, TokenLifetimeSeconds)),
            MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(SecondAccessToken, null, TokenLifetimeSeconds)));
        _reader.AccessTokenRejections = 1;
        _reader.MessagesByAccount[AccountB] = [Message(10)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        _reader.ReadAccountIds.ShouldBe([AccountA, AccountB, AccountB]);
        _reader.ReceivedCredentials.Skip(1).Select(credential => credential.Secret).ShouldBe([AccessToken, SecondAccessToken]);
        await _tokenClient.Received(2).RefreshAsync(RefreshToken, Arg.Any<CancellationToken>());
        await using var check = TestDatabase.CreateContext();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.LastError.ShouldBeNull();
        b.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task An_access_token_rejected_twice_is_recorded_after_exactly_one_retry_without_a_sign_in_flag_or_an_attempt()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        _context.MessageRefs.Add(PendingRef(AccountB, 3, attempts: 1));
        await _context.SaveChangesAsync();
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(
            MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, null, TokenLifetimeSeconds)),
            MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(SecondAccessToken, null, TokenLifetimeSeconds)));
        _reader.AccessTokenRejections = int.MaxValue;
        _reader.MessagesByAccount[AccountA] = [Message(10)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        result.Deferred.ShouldBe(0);
        _reader.ReadAccountIds.ShouldBe([AccountA, AccountB, AccountB]);
        await _tokenClient.Received(2).RefreshAsync(RefreshToken, Arg.Any<CancellationToken>());
        await using var check = TestDatabase.CreateContext();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.LastError.ShouldBe(nameof(MailboxLoginRejectedException));
        b.NeedsSignIn.ShouldBeFalse();
        (await check.MessageRefs.SingleAsync(message => message.SourceAccountId == AccountB)).Attempts.ShouldBe(1);
    }

    [Test]
    public async Task A_stored_unchecked_bulk_message_the_recheck_rejects_is_marked_checked_without_mailbox_access()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRechecked.ShouldBe(1);
        result.BulkRecheckPromoted.ShouldBe(0);
        result.Fetched.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBe([5]);
        _reader.StoredFetches.ShouldBeEmpty();
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Bulk);
        stored.BulkPreChecked.ShouldBeTrue();
        stored.Attempts.ShouldBe(0);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(FakeBulkChecker.TokensPerCall);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(StoredPosition);
    }

    [Test]
    public async Task The_recheck_sees_only_the_stored_sender_and_subject()
    {
        var checker = Substitute.For<IBulkRelevanceChecker>();
        checker.CheckAsync(
                Arg.Any<ConfiguredLlm>(), Arg.Any<SourceAccount>(), Arg.Any<MessageRef>(), Arg.Any<SourceMessage>(), Arg.Any<CancellationToken>())
            .Returns(new BulkCheckOutcome(false, 1, 0));
        await StoreUncheckedBulkAsync(AccountA, 5);
        var pipeline = CreatePipeline(new MessageRepository(_context), _distiller, bulkChecker: checker);

        await pipeline.RunOnceAsync(CancellationToken.None);

        await checker.Received(1).CheckAsync(
            Arg.Any<ConfiguredLlm>(),
            Arg.Is<SourceAccount>(account => account.Id == AccountA),
            Arg.Is<MessageRef>(messageRef => messageRef.ExternalId == $"{FakeSourceReader.UidValidity}:5"),
            Arg.Is<SourceMessage>(message => message.Uid == 5 && message.SenderName == StoredSenderName
                && message.SenderAddress == StoredSenderAddress && message.Subject == "Stored subject 5" && message.BodyText == string.Empty),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_stored_bulk_message_the_recheck_finds_relevant_is_read_again_and_becomes_a_note()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _bulkChecker.RelevantUids.Add(5);
        _reader.MessagesByAccount[AccountA] = [Message(5, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRechecked.ShouldBe(1);
        result.BulkRecheckPromoted.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        result.Fetched.ShouldBe(0);
        _reader.StoredFetches.ShouldBe([5]);
        _distiller.DistilledUids.ShouldBe([5]);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Distilled);
        (await check.MessageNotes.SingleAsync()).MessageRefId.ShouldBe(stored.Id);
        (await new MessageRepository(check).ListBulkAsync(AllBulk, CancellationToken.None)).Items.ShouldBeEmpty();
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(FakeBulkChecker.TokensPerCall + FakeDistiller.TokensPerCall);
        (await check.SourceAccounts.SingleAsync()).LastSeenUid.ShouldBe(StoredPosition);
    }

    [Test]
    public async Task A_relevant_stored_message_that_is_gone_from_the_mailbox_stays_bulk_and_is_marked_checked()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _bulkChecker.RelevantUids.Add(5);

        var first = await _pipeline.RunOnceAsync(CancellationToken.None);
        var second = await _pipeline.RunOnceAsync(CancellationToken.None);

        first.BulkRechecked.ShouldBe(1);
        first.BulkRecheckGone.ShouldBe(1);
        first.BulkRecheckPromoted.ShouldBe(0);
        second.BulkRechecked.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBe([5]);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Bulk);
        stored.BulkPreChecked.ShouldBeTrue();
        stored.BulkPromoted.ShouldBeFalse();
    }

    [Test]
    public async Task A_stored_message_of_an_earlier_folder_validity_is_marked_checked_without_a_check_or_a_mailbox_read()
    {
        await StoreUncheckedBulkAsync(AccountA, 5, uidValidity: FakeSourceReader.UidValidity - 1);
        _bulkChecker.RelevantUids.Add(5);
        _reader.MessagesByAccount[AccountA] = [Message(5, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRecheckGone.ShouldBe(1);
        result.BulkRechecked.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        _reader.StoredFetches.ShouldBeEmpty();
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).BulkPreChecked.ShouldBeTrue();
    }

    [Test]
    public async Task A_mailbox_that_cannot_be_reached_for_the_second_read_leaves_the_messages_unchecked_and_records_nothing()
    {
        await StoreUncheckedBulkAsync(AccountA, 5, receivedUtc: Now.AddMinutes(-1));
        await StoreUncheckedBulkAsync(AccountA, 6, receivedUtc: Now.AddMinutes(-2));
        _bulkChecker.RelevantUids.UnionWith([5, 6]);
        _reader.StoredFetchFailingAccounts.Add(AccountA);

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRechecked.ShouldBe(1);
        result.BulkRecheckPromoted.ShouldBe(0);
        result.Deferred.ShouldBe(0);
        result.Failed.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBe([5]);
        _reader.StoredFetches.ShouldBe([5]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.ToListAsync()).ShouldAllBe(message =>
            message.State == ProcessingState.Bulk && !message.BulkPreChecked && message.Attempts == 0 && message.BulkCheckTries == 0);
        (await check.MessageRefs.OrderBy(message => message.ExternalId).Select(message => message.BulkPromoted).ToListAsync())
            .ShouldBe([true, false]);
        var account = await check.SourceAccounts.SingleAsync();
        account.LastError.ShouldBeNull();
        account.LastSeenUid.ShouldBe(StoredPosition);
    }

    [Test]
    public async Task A_promoted_stored_message_whose_distillation_keeps_failing_ends_failed_after_the_last_attempt()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _bulkChecker.RelevantUids.Add(5);
        _distiller.UidsWithoutNote.Add(5);
        _reader.MessagesByAccount[AccountA] = [Message(5, isBulk: true)];

        var first = await _pipeline.RunOnceAsync(CancellationToken.None);
        await _pipeline.RunOnceAsync(CancellationToken.None);
        var third = await _pipeline.RunOnceAsync(CancellationToken.None);
        var fourth = await _pipeline.RunOnceAsync(CancellationToken.None);

        first.Deferred.ShouldBe(1);
        third.Failed.ShouldBe(1);
        fourth.BulkRechecked.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBe([5]);
        _distiller.DistilledUids.ShouldBe([5, 5, 5]);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Failed);
        stored.Attempts.ShouldBe(PipelineDefaults.MaxMessageAttempts);
        (await new MessageRepository(check).ListFailedAsync(AllFailed, CancellationToken.None)).Items.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_promoted_stored_message_that_cannot_be_read_uses_an_attempt_and_keeps_its_verdict()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _bulkChecker.RelevantUids.Add(5);
        _reader.UnreadableUids.Add(5);

        var first = await _pipeline.RunOnceAsync(CancellationToken.None);
        var second = await _pipeline.RunOnceAsync(CancellationToken.None);

        first.Deferred.ShouldBe(1);
        first.BulkRechecked.ShouldBe(1);
        second.Deferred.ShouldBe(1);
        second.BulkRechecked.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBe([5]);
        _reader.StoredFetches.ShouldBe([5, 5]);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Bulk);
        stored.BulkPreChecked.ShouldBeFalse();
        stored.BulkPromoted.ShouldBeTrue();
        stored.Attempts.ShouldBe(2);
        var listed = (await new MessageRepository(check).ListBulkAsync(AllBulk, CancellationToken.None)).Items.Single();
        listed.PreChecked.ShouldBeFalse();
        listed.Promoted.ShouldBeTrue();
    }

    [Test]
    public async Task A_promoted_stored_message_that_meets_the_used_up_budget_waits_without_using_an_attempt()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _bulkChecker.RelevantUids.Add(5);
        _reader.MessagesByAccount[AccountA] = [Message(5, isBulk: true)];
        _context.LlmUsageDays.Add(new LlmUsageDay { Day = DateOnly.FromDateTime(Now), InputTokens = Budget - FakeBulkChecker.TokensPerCall });
        await _context.SaveChangesAsync();

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRechecked.ShouldBe(1);
        result.BulkRecheckPromoted.ShouldBe(0);
        _distiller.DistilledUids.ShouldBeEmpty();
        await using (var check = TestDatabase.CreateContext())
        {
            var stored = await check.MessageRefs.SingleAsync();
            stored.State.ShouldBe(ProcessingState.Bulk);
            stored.BulkPreChecked.ShouldBeFalse();
            stored.BulkPromoted.ShouldBeTrue();
            stored.Attempts.ShouldBe(0);
            stored.BulkCheckTries.ShouldBe(0);
        }

        await _context.LlmUsageDays.ExecuteUpdateAsync(setters => setters.SetProperty(day => day.InputTokens, 0));
        var next = await _pipeline.RunOnceAsync(CancellationToken.None);

        next.BulkRechecked.ShouldBe(0);
        next.BulkRecheckPromoted.ShouldBe(1);
        _bulkChecker.CheckedUids.ShouldBe([5]);
        _distiller.DistilledUids.ShouldBe([5]);
        await using var after = TestDatabase.CreateContext();
        (await after.MessageRefs.SingleAsync()).State.ShouldBe(ProcessingState.Distilled);
    }

    [Test]
    public async Task A_promoted_stored_message_waits_without_a_mailbox_read_or_an_llm_call_while_the_provider_is_down()
    {
        await StorePromotedBulkAsync(AccountA, 5);
        _bulkChecker.UidsWithUnavailableProvider.Add(StoredPosition + 1);
        _reader.MessagesByAccount[AccountA] = [Message(5, isBulk: true), Message(StoredPosition + 1, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        _reader.StoredFetches.ShouldBeEmpty();
        _distiller.DistilledUids.ShouldBeEmpty();
        _bulkChecker.CheckedUids.ShouldBe([StoredPosition + 1]);
        result.BulkRechecked.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:5");
        stored.BulkPromoted.ShouldBeTrue();
        stored.Attempts.ShouldBe(0);
    }

    [Test]
    public async Task A_promoted_stored_message_whose_provider_fails_during_the_distillation_keeps_its_verdict()
    {
        await StorePromotedBulkAsync(AccountA, 5);
        _distiller.UidsWithUnavailableProvider.Add(5);
        _reader.MessagesByAccount[AccountA] = [Message(5, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.LlmUnavailable.ShouldBe(1);
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Bulk);
        stored.BulkPromoted.ShouldBeTrue();
        stored.Attempts.ShouldBe(0);
    }

    [Test]
    public async Task Without_a_usable_llm_or_with_the_budget_used_up_stored_bulk_mail_is_not_rechecked()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _llmFactory.Configured = false;
        var withoutLlm = await _pipeline.RunOnceAsync(CancellationToken.None);
        _llmFactory.Configured = true;
        _context.LlmUsageDays.Add(new LlmUsageDay { Day = DateOnly.FromDateTime(Now), InputTokens = Budget });
        await _context.SaveChangesAsync();

        var overBudget = await _pipeline.RunOnceAsync(CancellationToken.None);

        withoutLlm.BulkRechecked.ShouldBe(0);
        overBudget.BulkRechecked.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.BulkPreChecked.ShouldBeFalse();
        stored.BulkCheckTries.ShouldBe(0);
    }

    [Test]
    public async Task An_unavailable_provider_in_the_recheck_consumes_no_try_and_stops_further_checks_in_the_pass()
    {
        await StoreUncheckedBulkAsync(AccountA, 5, receivedUtc: Now.AddMinutes(-1));
        await StoreUncheckedBulkAsync(AccountA, 6, receivedUtc: Now.AddMinutes(-2));
        _bulkChecker.UidsWithUnavailableProvider.Add(5);

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        _bulkChecker.CheckedUids.ShouldBe([5]);
        result.BulkRecheckGivenUp.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.ToListAsync()).ShouldAllBe(message => !message.BulkPreChecked && message.BulkCheckTries == 0);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(FakeBulkChecker.TokensPerCall);
    }

    [Test]
    public async Task A_provider_that_went_down_for_new_mail_prevents_any_recheck_in_the_pass()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _bulkChecker.UidsWithUnavailableProvider.Add(StoredPosition + 1);
        _reader.MessagesByAccount[AccountA] = [Message(StoredPosition + 1, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRechecked.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBe([StoredPosition + 1]);
    }

    [Test]
    public async Task A_recheck_without_a_usable_answer_is_given_up_after_the_last_try_and_never_checked_again()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _bulkChecker.UidsWithoutAnswer.Add(5);

        var results = new List<PipelineRunResult>();
        for (var pass = 0; pass <= BulkCheckDefaults.MaxCheckTries; pass++)
        {
            results.Add(await _pipeline.RunOnceAsync(CancellationToken.None));
        }

        _bulkChecker.CheckedUids.Count.ShouldBe(BulkCheckDefaults.MaxCheckTries);
        results.Sum(result => result.BulkRecheckGivenUp).ShouldBe(1);
        results[BulkCheckDefaults.MaxCheckTries - 1].BulkRecheckGivenUp.ShouldBe(1);
        results[BulkCheckDefaults.MaxCheckTries].BulkRechecked.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.State.ShouldBe(ProcessingState.Bulk);
        stored.BulkPreChecked.ShouldBeTrue();
        stored.BulkCheckTries.ShouldBe(BulkCheckDefaults.MaxCheckTries);
        stored.Attempts.ShouldBe(0);
    }

    [Test]
    public async Task A_recheck_that_throws_counts_as_a_try_without_a_usable_answer()
    {
        await StoreUncheckedBulkAsync(AccountA, 5);
        _bulkChecker.UidsThatThrow.Add(5);

        for (var pass = 0; pass <= BulkCheckDefaults.MaxCheckTries; pass++)
        {
            await _pipeline.RunOnceAsync(CancellationToken.None);
        }

        _bulkChecker.CheckedUids.Count.ShouldBe(BulkCheckDefaults.MaxCheckTries);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).BulkPreChecked.ShouldBeTrue();
    }

    [Test]
    public async Task A_new_bulk_message_without_a_usable_answer_uses_its_first_try_and_is_not_checked_again_in_the_same_pass()
    {
        _bulkChecker.UidsWithoutAnswer.Add(10);
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];

        var first = await _pipeline.RunOnceAsync(CancellationToken.None);
        var second = await _pipeline.RunOnceAsync(CancellationToken.None);

        first.BulkUnchecked.ShouldBe(1);
        first.BulkRechecked.ShouldBe(0);
        second.BulkRechecked.ShouldBe(1);
        _bulkChecker.CheckedUids.ShouldBe([10, 10]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).BulkCheckTries.ShouldBe(2);
    }

    [Test]
    public async Task A_pass_rechecks_at_most_the_limit_per_account_newest_first()
    {
        var total = BulkCheckDefaults.RecheckLimitPerAccount + 2;
        for (var uid = 1; uid <= total; uid++)
        {
            await StoreUncheckedBulkAsync(AccountA, uid, receivedUtc: Now.AddMinutes(uid));
        }

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRechecked.ShouldBe(BulkCheckDefaults.RecheckLimitPerAccount);
        _bulkChecker.CheckedUids.ShouldBe(Enumerable.Range(3, BulkCheckDefaults.RecheckLimitPerAccount).Reverse().Select(uid => (long)uid));
    }

    [Test]
    public async Task Bulk_mail_stored_unchecked_in_this_pass_does_not_use_up_the_recheck_limit_of_older_mail()
    {
        await StoreUncheckedBulkAsync(AccountA, 5, receivedUtc: Now.AddDays(-1));
        var newUids = Enumerable.Range(1, BulkCheckDefaults.RecheckLimitPerAccount).Select(index => StoredPosition + index).ToList();
        _bulkChecker.UidsWithoutAnswer.UnionWith(newUids);
        _reader.MessagesByAccount[AccountA] = newUids.Select(uid => Message(uid, isBulk: true)).ToList();

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkUnchecked.ShouldBe(BulkCheckDefaults.RecheckLimitPerAccount);
        result.BulkRechecked.ShouldBe(1);
        _bulkChecker.CheckedUids.ShouldBe(newUids.Append(5));
    }

    [Test]
    public async Task A_promoted_bulk_message_that_has_to_wait_is_not_prechecked_or_counted_again_in_the_next_pass()
    {
        _bulkChecker.RelevantUids.Add(10);
        _reader.MessagesByAccount[AccountA] = [Message(10, isBulk: true)];
        _context.LlmUsageDays.Add(new LlmUsageDay { Day = DateOnly.FromDateTime(Now), InputTokens = Budget - FakeBulkChecker.TokensPerCall });
        await _context.SaveChangesAsync();

        var first = await _pipeline.RunOnceAsync(CancellationToken.None);
        await _context.LlmUsageDays.ExecuteUpdateAsync(setters => setters.SetProperty(day => day.InputTokens, 0));
        var second = await _pipeline.RunOnceAsync(CancellationToken.None);

        first.BulkPromoted.ShouldBe(1);
        first.SkippedForBudget.ShouldBe(1);
        second.BulkPromoted.ShouldBe(0);
        second.Distilled.ShouldBe(1);
        _bulkChecker.CheckedUids.ShouldBe([10]);
        _distiller.DistilledUids.ShouldBe([10]);
    }

    [Test]
    public async Task A_microsoft_account_gets_its_stored_message_read_again_after_one_rejected_token()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        await _context.SaveChangesAsync();
        await StoreUncheckedBulkAsync(AccountB, 5);
        _bulkChecker.RelevantUids.Add(5);
        _reader.MessagesByAccount[AccountB] = [Message(5, isBulk: true)];
        _reader.StoredAccessTokenRejections = 1;
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(
            MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, null, TokenLifetimeSeconds)),
            MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(SecondAccessToken, null, TokenLifetimeSeconds)));

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRecheckPromoted.ShouldBe(1);
        _reader.StoredFetches.ShouldBe([5, 5]);
        _reader.ReceivedCredentials.TakeLast(2).Select(credential => credential.Secret).ShouldBe([AccessToken, SecondAccessToken]);
        await _tokenClient.Received(2).RefreshAsync(RefreshToken, Arg.Any<CancellationToken>());
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync(account => account.Id == AccountB)).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_token_rejected_twice_for_the_second_read_leaves_the_message_unchecked_and_records_no_error()
    {
        _context.SourceAccounts.Add(MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken)));
        await _context.SaveChangesAsync();
        await StoreUncheckedBulkAsync(AccountB, 5);
        _bulkChecker.RelevantUids.Add(5);
        _reader.MessagesByAccount[AccountB] = [Message(5, isBulk: true)];
        _reader.StoredAccessTokenRejections = int.MaxValue;
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(
            MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, null, TokenLifetimeSeconds)),
            MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(SecondAccessToken, null, TokenLifetimeSeconds)));

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRecheckPromoted.ShouldBe(0);
        _reader.StoredFetches.ShouldBe([5, 5]);
        await using var check = TestDatabase.CreateContext();
        var b = await check.SourceAccounts.SingleAsync(account => account.Id == AccountB);
        b.LastError.ShouldBeNull();
        b.LastSeenUid.ShouldBe(StoredPosition);
        var stored = await check.MessageRefs.SingleAsync();
        stored.BulkPreChecked.ShouldBeFalse();
        stored.BulkPromoted.ShouldBeTrue();
        stored.Attempts.ShouldBe(0);
        stored.BulkCheckTries.ShouldBe(0);
    }

    [Test]
    public async Task An_account_that_needs_a_new_sign_in_gets_no_recheck()
    {
        var account = MicrosoftAccount(AccountB, "B", _protector.Protect(RefreshToken));
        account.NeedsSignIn = true;
        _context.SourceAccounts.Add(account);
        await _context.SaveChangesAsync();
        await StoreUncheckedBulkAsync(AccountB, 5);

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRechecked.ShouldBe(0);
        _bulkChecker.CheckedUids.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_whose_normal_read_failed_gets_no_recheck_and_the_next_account_is_rechecked()
    {
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", _protector.Protect(MailboxPassword)));
        await _context.SaveChangesAsync();
        await StoreUncheckedBulkAsync(AccountA, 5);
        await StoreUncheckedBulkAsync(AccountB, 6);
        _reader.FailingAccounts.Add(AccountA);

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRechecked.ShouldBe(1);
        _bulkChecker.CheckedUids.ShouldBe([6]);
    }

    [Test]
    public async Task A_failing_second_read_in_one_account_does_not_stop_the_recheck_of_the_next_account()
    {
        _context.SourceAccounts.Add(NewAccount(AccountB, "B", _protector.Protect(MailboxPassword)));
        await _context.SaveChangesAsync();
        await StoreUncheckedBulkAsync(AccountA, 5);
        await StoreUncheckedBulkAsync(AccountB, 6);
        _bulkChecker.RelevantUids.UnionWith([5, 6]);
        _reader.StoredFetchFailingAccounts.Add(AccountA);
        _reader.MessagesByAccount[AccountB] = [Message(6, isBulk: true)];

        var result = await _pipeline.RunOnceAsync(CancellationToken.None);

        result.BulkRecheckPromoted.ShouldBe(1);
        _distiller.DistilledUids.ShouldBe([6]);
    }

    [Test]
    public async Task No_log_entry_of_a_recheck_carries_the_sender_the_subject_or_a_failure_text()
    {
        var logs = new LogCapture();
        await StoreUncheckedBulkAsync(AccountA, 5, receivedUtc: Now.AddMinutes(-1));
        await StoreUncheckedBulkAsync(AccountA, 6, receivedUtc: Now.AddMinutes(-2));
        _bulkChecker.UidsThatThrow.Add(5);
        _bulkChecker.FailureMessage = "CHECKER-FAILURE-TEXT-9a1c";
        _bulkChecker.RelevantUids.Add(6);
        _reader.StoredFetchFailingAccounts.Add(AccountA);
        _reader.FailureMessage = "MAILBOX-FAILURE-TEXT-3e7f";
        var pipeline = CreatePipeline(new MessageRepository(_context), _distiller, new CapturingLogger<DistillPipeline>(logs));

        await pipeline.RunOnceAsync(CancellationToken.None);

        logs.Messages.ShouldNotBeEmpty();
        logs.Exceptions.ShouldBeEmpty();
        var logged = string.Join("\n", logs.AllText);
        foreach (var secret in new[] { StoredSenderName, StoredSenderAddress, "Stored subject", _bulkChecker.FailureMessage, _reader.FailureMessage })
        {
            logged.ShouldNotContain(secret);
        }
    }

    private async Task StorePromotedBulkAsync(Guid accountId, long uid)
    {
        await StoreUncheckedBulkAsync(accountId, uid);
        var stored = await _context.MessageRefs.SingleAsync(message => message.ExternalId == $"{FakeSourceReader.UidValidity}:{uid}");
        stored.BulkPromoted = true;
        await _context.SaveChangesAsync();
    }

    private static async Task<MessageRef> SingleRefAsync()
    {
        await using var check = TestDatabase.CreateContext();
        return await check.MessageRefs.AsNoTracking().SingleAsync();
    }

    private async Task StoreUncheckedBulkAsync(
        Guid accountId, long uid, long uidValidity = FakeSourceReader.UidValidity, DateTime? receivedUtc = null,
        string? internetMessageId = null)
    {
        await _context.SourceAccounts.Where(account => account.Id == accountId).ExecuteUpdateAsync(setters => setters
            .SetProperty(account => account.UidValidity, FakeSourceReader.UidValidity)
            .SetProperty(account => account.LastSeenUid, StoredPosition));
        _context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = $"{uidValidity}:{uid}", Platform = MessagePlatform.Mail,
            SenderName = StoredSenderName, SenderAddress = StoredSenderAddress, Subject = $"Stored subject {uid}",
            ReceivedUtc = receivedUtc ?? Now, State = ProcessingState.Bulk, CreatedUtc = Now, InternetMessageId = internetMessageId,
        });
        await _context.SaveChangesAsync();
    }

    private static SourceAccount MicrosoftAccount(Guid id, string name, string protectedRefreshToken) => new()
    {
        Id = id, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = name, Host = "outlook.office365.com", Port = 993, UseSsl = true,
        UserName = "someone@outlook.com", ProtectedSecret = protectedRefreshToken, Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
    };

    private static MessageRef PendingRef(Guid accountId, long uid, int attempts) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = $"{FakeSourceReader.UidValidity}:{uid}", Platform = MessagePlatform.Mail,
        ReceivedUtc = Now, State = ProcessingState.Pending, Attempts = attempts, CreatedUtc = Now,
    };

    private static void AssertStoredUnchecked(PipelineRunResult result)
    {
        result.Bulk.ShouldBe(1);
        result.BulkUnchecked.ShouldBe(1);
        result.BulkPromoted.ShouldBe(0);
        result.Deferred.ShouldBe(0);
    }

    private static MessageDistiller NewDistiller() => new();

    private static ILLMProvider ProviderRejectingSubject(string subjectMarker, bool probePasses)
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
            call.Arg<LLMProviderRequest>().Message.Contains(subjectMarker)
                ? new LLMProviderResponse { Success = false, Error = "400" }
                : new LLMProviderResponse { Content = ValidNoteJson });
        provider.TestModelAsync(Arg.Any<string>(), Arg.Any<string?>())
            .Returns(new LLMModelTestResult("m", "m", probePasses, probePasses ? null : "down", 1));
        return provider;
    }

    private static SourceAccount NewAccount(Guid id, string name, string protectedSecret) => new()
    {
        Id = id, DisplayName = name, Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
        ProtectedSecret = protectedSecret, Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
    };

    private static SourceMessage MessageWith(long uid, string name, string address, string subject) => new(
        uid, $"{FakeSourceReader.UidValidity}:{uid}", name, address, subject, Now, "Body", false, MessagePlatform.Mail);

    private static SourceMessage Message(long uid, bool isBulk = false) => new(
        uid, $"{FakeSourceReader.UidValidity}:{uid}", "Anna", "anna@example.org", $"Subject {uid}",
        Now, "Body", isBulk, MessagePlatform.Mail);
}
