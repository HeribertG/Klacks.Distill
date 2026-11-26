// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class DistillPipelineTests
{
    private const int Budget = 1000;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AccountB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private DistillDbContext _context = null!;
    private FakeSourceReader _reader = null!;
    private FakeDistiller _distiller = null!;
    private FakeLlmProviderFactory _llmFactory = null!;
    private DataProtectionSecretProtector _protector = null!;
    private DistillPipeline _pipeline = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _reader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        _llmFactory = new FakeLlmProviderFactory();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());

        _context.SourceAccounts.Add(NewAccount(AccountA, "A", _protector.Protect("secret")));
        await _context.SaveChangesAsync();

        _pipeline = new DistillPipeline(
            new SourceAccountRepository(_context),
            new MessageRepository(_context),
            new LlmUsageRepository(_context),
            _reader,
            _distiller,
            _protector,
            new FixedClock(Now),
            _llmFactory,
            Options.Create(new DistillOptions { DailyTokenBudget = Budget }),
            NullLogger<DistillPipeline>.Instance);
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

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
    public async Task A_bulk_message_is_stored_without_an_llm_call()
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

    private static SourceAccount NewAccount(Guid id, string name, string protectedSecret) => new()
    {
        Id = id, DisplayName = name, Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
        ProtectedSecret = protectedSecret, Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
    };

    private static SourceMessage Message(long uid, bool isBulk = false) => new(
        uid, $"{FakeSourceReader.UidValidity}:{uid}", "Anna", "anna@example.org", $"Subject {uid}",
        Now, "Body", isBulk, MessagePlatform.Mail);
}
