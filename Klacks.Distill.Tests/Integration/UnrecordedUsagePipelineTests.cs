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

/// <summary>
/// Amendment W, item 1: model calls whose token usage cannot be stored. The real usage repository meets a real refusal of the test
/// database (<see cref="UsageTableRefusal"/>, a full disk), on the context the message repository shares. The note a call produced is
/// stored anyway, the unstored tokens count against the budget in the same process, and after three refused usage writes in a row no
/// model call is made (the mails wait as pending, the counters name <see cref="ModelGateCauses.UsageNotRecordable"/>) until the probe at
/// the start of a pass finds the table accepting writes again.
/// </summary>
[TestFixture]
public class UnrecordedUsagePipelineTests
{
    private const int Budget = 100000;
    private const int SixPasses = 6;
    private const string MailboxPassword = "mailbox-secret-4b1e";
    private const long FirstUid = 10;
    private const long SecondNewUid = 11;
    private const string ProbeFailureText = "probe broke";
    private const string SlackToken = "xoxp-1111-2222-token-marker-5f6a";
    private const string SlackConversation = "D0CONV01";
    private const string SlackTs = "1795766400.000001";
    private const long LastUid = 14;
    private const long BulkUid = 13;
    private const long StoredBulkUid = 5;
    private const long StoredPromotedUid = 6;
    private const int CallsWithinTwoCallBudget = 2;

    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now);
    private static readonly Guid MailAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid SlackAccount = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());
    private FakeSourceReader _reader = null!;
    private FakeChatSourceReader _chatReader = null!;
    private FakeDistiller _distiller = null!;
    private FakeBulkChecker _bulkChecker = null!;
    private UsageRecordingBreaker _breaker = null!;
    private DistillDbContext _context = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await UsageTableRefusal.AcceptWritesAsync();
        _reader = new FakeSourceReader();
        _chatReader = new FakeChatSourceReader();
        _distiller = new FakeDistiller();
        _bulkChecker = new FakeBulkChecker();
        _breaker = new UsageRecordingBreaker();
        _context = TestDatabase.CreateContext();
        _context.SourceAccounts.Add(new SourceAccount
        {
            Id = MailAccount, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = _protector.Protect(MailboxPassword), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        await _context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await UsageTableRefusal.AcceptWritesAsync();
        await _context.DisposeAsync();
    }

    [Test]
    public async Task A_usage_table_that_refuses_writes_for_six_passes_costs_at_most_three_model_calls_and_loses_no_note()
    {
        _reader.MessagesByAccount[MailAccount] = MailsFrom(FirstUid, LastUid);
        await UsageTableRefusal.RefuseWritesAsync(UsageTableRefusal.DiskFullState);
        var pipeline = CreatePipeline();

        var results = new List<PipelineRunResult>();
        for (var pass = 1; pass <= SixPasses; pass++)
        {
            results.Add(await pipeline.RunOnceAsync(CancellationToken.None));
        }

        _distiller.DistilledUids.Count.ShouldBe(PipelineDefaults.FailedUsageWritesBeforeModelGateCloses);
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        var distilled = _distiller.DistilledUids.ToList();
        (await NotedUidsAsync()).ShouldBe(distilled, ignoreOrder: true);
        foreach (var uid in MailsFrom(FirstUid, LastUid).Select(mail => mail.Uid).Except(distilled))
        {
            (await RefOfAsync(uid)).ShouldNotBeNull().State.ShouldBe(ProcessingState.Pending);
        }

        results.ShouldAllBe(result => result.ModelGateCause == ModelGateCauses.UsageNotRecordable);
        results[^1].LlmUnavailable.ShouldBe(MailsFrom(FirstUid, LastUid).Count - distilled.Count);
        var account = await ReadAccountAsync();
        (account.LastError, account.FailingMailPasses, account.LastSeenUid).ShouldBe(((string?)null, 0, (long?)distilled.Max()));
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync(reference => reference.State == ProcessingState.Failed)).ShouldBe(0);
    }

    [Test]
    public async Task Tokens_whose_usage_could_not_be_stored_count_against_the_budget_in_the_same_process()
    {
        _reader.MessagesByAccount[MailAccount] = MailsFrom(FirstUid, LastUid);
        await UsageTableRefusal.RefuseWritesAsync(UsageTableRefusal.DiskFullState);
        var pipeline = CreatePipeline(budget: CallsWithinTwoCallBudget * FakeDistiller.TokensPerCall);

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.DistilledUids.Count.ShouldBe(CallsWithinTwoCallBudget);
        (result.SkippedForBudget, result.ModelGateCause).ShouldBe((1, (string?)null));
        (await NotedUidsAsync()).Count.ShouldBe(CallsWithinTwoCallBudget);
    }

    [Test]
    public async Task After_the_usage_table_accepts_writes_again_the_next_pass_distils_the_waiting_mails_and_the_status_is_clean()
    {
        var mails = MailsFrom(FirstUid, LastUid);
        _reader.MessagesByAccount[MailAccount] = mails;
        await UsageTableRefusal.RefuseWritesAsync(UsageTableRefusal.DiskFullState);
        var pipeline = CreatePipeline();
        await pipeline.RunOnceAsync(CancellationToken.None);
        await pipeline.RunOnceAsync(CancellationToken.None);
        await UsageTableRefusal.AcceptWritesAsync();

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        (result.ModelGateCause, result.LlmUnavailable).ShouldBe(((string?)null, 0));
        result.Distilled.ShouldBe(mails.Count - PipelineDefaults.FailedUsageWritesBeforeModelGateCloses);
        _distiller.DistilledUids.ShouldBe(mails.Select(mail => mail.Uid).ToList());
        (await NotedUidsAsync()).Count.ShouldBe(mails.Count);
        await using var check = TestDatabase.CreateContext();
        (await new LlmUsageRepository(check).GetTotalTokensAsync(Today, CancellationToken.None))
            .ShouldBe(mails.Count * FakeDistiller.TokensPerCall);
        (await ReadAccountAsync()).LastSeenUid.ShouldBe(LastUid);
        _breaker.GateClosed.ShouldBeFalse();
    }

    [Test]
    public async Task With_the_gate_closed_neither_the_bulk_pre_check_nor_the_stored_bulk_re_check_calls_a_model()
    {
        await SeedStoredBulkAsync(StoredBulkUid, promoted: false);
        await SeedStoredBulkAsync(StoredPromotedUid, promoted: true);
        _reader.MessagesByAccount[MailAccount] = [.. MailsFrom(FirstUid, BulkUid - 1), Mail(BulkUid) with { IsBulk = true }];
        await UsageTableRefusal.RefuseWritesAsync(UsageTableRefusal.DiskFullState);
        var pipeline = CreatePipeline();

        await pipeline.RunOnceAsync(CancellationToken.None);
        await pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.DistilledUids.Count.ShouldBe(PipelineDefaults.FailedUsageWritesBeforeModelGateCloses);
        _bulkChecker.CheckedUids.ShouldBeEmpty();
        _reader.StoredFetches.ShouldBeEmpty();
        var bulk = (await RefOfAsync(BulkUid)).ShouldNotBeNull();
        (bulk.State, bulk.BulkPreChecked).ShouldBe((ProcessingState.Bulk, false));
    }

    [Test]
    public async Task When_the_pre_check_of_a_stored_bulk_mail_is_the_third_refused_usage_write_it_is_promoted_but_not_distilled_in_this_pass()
    {
        await SeedStoredBulkAsync(StoredBulkUid, promoted: false);
        _bulkChecker.RelevantUids.Add(StoredBulkUid);
        _reader.MessagesByAccount[MailAccount] = [Mail(StoredBulkUid), .. MailsFrom(FirstUid, SecondNewUid)];
        await UsageTableRefusal.RefuseWritesAsync(UsageTableRefusal.DiskFullState);
        var pipeline = CreatePipeline();

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.DistilledUids.ShouldBe([FirstUid, SecondNewUid]);
        _bulkChecker.CheckedUids.ShouldBe([StoredBulkUid]);
        _reader.StoredFetches.ShouldBeEmpty();
        var stored = (await RefOfAsync(StoredBulkUid)).ShouldNotBeNull();
        (stored.State, stored.BulkPromoted, stored.BulkPreChecked).ShouldBe((ProcessingState.Bulk, true, false));
        (await NotedUidsAsync()).ShouldBe([FirstUid, SecondNewUid], ignoreOrder: true);
        (result.ModelGateCause, result.BulkRechecked, result.BulkRecheckPromoted, result.LlmUnavailable)
            .ShouldBe((ModelGateCauses.UsageNotRecordable, 1, 0, 1));
    }

    [Test]
    public async Task A_probe_that_fails_with_any_other_exception_leaves_the_gate_as_it_is_and_the_pass_still_reads_every_account()
    {
        TripTheBreaker();
        _reader.MessagesByAccount[MailAccount] = MailsFrom(FirstUid, SecondNewUid);
        _chatReader.MessagesByAccount[SlackAccount] = [SlackMessage()];
        await AddNotifyOnlySlackAccountAsync();
        var usage = Substitute.For<ILlmUsageRepository>();
        usage.GetTotalTokensAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(0);
        usage.AddAsync(default, default, default, default)
            .ReturnsForAnyArgs(_ => Task.FromException(new InvalidOperationException(ProbeFailureText)));
        var pipeline = CreatePipeline(usageRepository: usage);

        PipelineRunResult result = null!;
        await Should.NotThrowAsync(async () => result = await pipeline.RunOnceAsync(CancellationToken.None));

        _breaker.GateClosed.ShouldBeTrue();
        (result.ModelGateCause, result.Notified, result.LlmUnavailable).ShouldBe((ModelGateCauses.UsageNotRecordable, 1, 2));
        _distiller.DistilledUids.ShouldBeEmpty();
        await usage.Received(1).AddAsync(Arg.Any<DateOnly>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_cancellation_of_the_pass_during_the_probe_still_ends_the_pass()
    {
        TripTheBreaker();
        using var cancellation = new CancellationTokenSource();
        var usage = Substitute.For<ILlmUsageRepository>();
        usage.AddAsync(default, default, default, default).ReturnsForAnyArgs(_ =>
        {
            cancellation.Cancel();
            return Task.FromException(new OperationCanceledException(cancellation.Token));
        });
        var logs = new LogCapture();
        var pipeline = CreatePipeline(usageRepository: usage, logger: new CapturingLogger<DistillPipeline>(logs));

        await Should.ThrowAsync<OperationCanceledException>(() => pipeline.RunOnceAsync(cancellation.Token));

        logs.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_probe_over_two_days_opens_the_gate_with_the_first_day_even_when_the_second_days_write_fails()
    {
        var yesterday = Today.AddDays(-1);
        _breaker.RecordFailedWrite(yesterday, FakeDistiller.TokensPerCall, 0);
        _breaker.RecordFailedWrite(yesterday, FakeDistiller.TokensPerCall, 0);
        _breaker.RecordFailedWrite(Today, FakeDistiller.TokensPerCall, 0);
        var usage = Substitute.For<ILlmUsageRepository>();
        usage.GetTotalTokensAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(0);
        usage.AddAsync(Today, Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new UsageStorageException(new InvalidOperationException(ProbeFailureText))));

        var result = await CreatePipeline(usageRepository: usage).RunOnceAsync(CancellationToken.None);

        _breaker.GateClosed.ShouldBeFalse();
        result.ModelGateCause.ShouldBeNull();
        _breaker.Unwritten().ShouldBe([new UnwrittenUsage(Today, FakeDistiller.TokensPerCall, 0)]);
        await usage.Received(1).AddAsync(yesterday, 2 * FakeDistiller.TokensPerCall, 0, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_failed_probe_does_not_count_toward_the_three_failed_writes_that_close_the_gate()
    {
        _breaker.RecordFailedWrite(Today, FakeDistiller.TokensPerCall, 0);
        _breaker.RecordFailedWrite(Today, FakeDistiller.TokensPerCall, 0);
        var mails = MailsFrom(FirstUid, LastUid);
        _reader.MessagesByAccount[MailAccount] = mails;
        await UsageTableRefusal.RefuseWritesAsync(UsageTableRefusal.DiskFullState);

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _distiller.DistilledUids.ShouldBe([FirstUid]);
        (result.ModelGateCause, result.LlmUnavailable).ShouldBe((ModelGateCauses.UsageNotRecordable, mails.Count - 1));
        (await NotedUidsAsync()).ShouldBe([FirstUid]);
    }

    private void TripTheBreaker()
    {
        for (var failure = 0; failure < PipelineDefaults.FailedUsageWritesBeforeModelGateCloses; failure++)
        {
            _breaker.RecordFailedWrite(Today, FakeDistiller.TokensPerCall, 0);
        }
    }

    private async Task AddNotifyOnlySlackAccountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = _protector.Protect(SlackToken),
            ProcessingMode = SourceProcessingMode.NotifyOnly, IsEnabled = true, CreatedUtc = Now,
            ExternalTeamId = "T0TEAM01", ExternalUserId = "U0SELF01",
        });
        await context.SaveChangesAsync();
    }

    private static SourceMessage SlackMessage() => new(
        0, ChatMessageId.Build(SlackConversation, SlackTs), "Anna", "U0ANNA01", "Anna", Now, "Hallo", false, MessagePlatform.Slack,
        ChatContext.DirectMessage, [], null);

    private async Task SeedStoredBulkAsync(long uid, bool promoted)
    {
        await using var seed = TestDatabase.CreateContext();
        seed.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = MailAccount, ExternalId = ExternalOf(uid), Platform = MessagePlatform.Mail,
            SenderName = "News", SenderAddress = "news@example.org", Subject = $"Subject {uid}", ReceivedUtc = Now.AddDays(-uid),
            State = ProcessingState.Bulk, BulkPromoted = promoted, CreatedUtc = Now,
        });
        await seed.SaveChangesAsync();
    }

    private static List<SourceMessage> MailsFrom(long first, long last)
    {
        var mails = new List<SourceMessage>();
        for (var uid = first; uid <= last; uid++)
        {
            mails.Add(Mail(uid));
        }

        return mails;
    }

    private static SourceMessage Mail(long uid) => new(
        uid, ExternalOf(uid), "Anna", "anna@example.org", $"Subject {uid}", Now, "Body", false, MessagePlatform.Mail);

    private static string ExternalOf(long uid) => $"{FakeSourceReader.UidValidity}:{uid}";

    private static async Task<List<long>> NotedUidsAsync()
    {
        await using var check = TestDatabase.CreateContext();
        var externalIds = await (from note in check.MessageNotes
                                 join reference in check.MessageRefs on note.MessageRefId equals reference.Id
                                 select reference.ExternalId).ToListAsync();
        return externalIds.Select(externalId => long.Parse(externalId[(externalId.IndexOf(':') + 1)..])).ToList();
    }

    private static async Task<SourceAccount> ReadAccountAsync()
    {
        await using var check = TestDatabase.CreateContext();
        return await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == MailAccount);
    }

    private static async Task<MessageRef?> RefOfAsync(long uid)
    {
        await using var check = TestDatabase.CreateContext();
        return await check.MessageRefs.AsNoTracking().SingleOrDefaultAsync(reference => reference.ExternalId == ExternalOf(uid));
    }

    [Test]
    public async Task The_usage_of_a_model_call_is_stored_even_when_the_pass_is_cancelled_during_that_call()
    {
        _reader.MessagesByAccount[MailAccount] = MailsFrom(FirstUid, FirstUid);
        using var cancellation = new CancellationTokenSource();
        var pipeline = CreatePipeline(distiller: new HookedDistiller(_distiller, () =>
        {
            cancellation.Cancel();
            return Task.CompletedTask;
        }));

        try
        {
            await pipeline.RunOnceAsync(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
        }

        await using var check = TestDatabase.CreateContext();
        (await new LlmUsageRepository(check).GetTotalTokensAsync(Today, CancellationToken.None)).ShouldBe(FakeDistiller.TokensPerCall);
    }

    private DistillPipeline CreatePipeline(
        int budget = Budget, ILlmUsageRepository? usageRepository = null, ILogger<DistillPipeline>? logger = null,
        IMessageDistiller? distiller = null) => new(
        new SourceAccountRepository(_context),
        new MessageRepository(_context),
        usageRepository ?? new LlmUsageRepository(_context),
        _reader,
        _chatReader,
        new ChatCursorRepository(_context),
        distiller ?? _distiller,
        _bulkChecker,
        new MailboxCredentialResolver(
            new SourceAccountRepository(_context),
            _protector,
            Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions()),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now),
        new FakeLlmProviderFactory(),
        new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, budget, StartGreetingMode.Model)),
        logger ?? NullLogger<DistillPipeline>.Instance,
        usageBreaker: _breaker);
}
