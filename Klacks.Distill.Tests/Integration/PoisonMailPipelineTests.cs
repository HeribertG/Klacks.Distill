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
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// One mail that fails every time it is processed must not block its mailbox for good (Amendment R): the mail pass counts the failed
/// passes in a row on the same mail on the account, records the mail as failed without its text at the third and goes on with the mails
/// behind it; a failure that is not about one mail (here: a database that refuses every write) counts nothing and skips nothing.
/// </summary>
[TestFixture]
public class PoisonMailPipelineTests
{
    private const int Budget = 100000;
    private const string MailboxPassword = "mailbox-secret-7c2f";
    private const long FirstUid = 10;
    private const long PoisonUid = 11;
    private const long SecondPoisonUid = 12;
    private const long BehindUid = 12;
    private const long LastUid = 13;
    private const int SixPasses = 6;
    private const int HeaderWriteAtTheSkip = 1;
    private const int FailedAddsPerSkip = 2;
    private const string PostgresSeverity = "ERROR";
    private const string DiskFullState = "53100";
    private const string UniqueViolationState = "23505";
    private const string DeadlockState = "40P01";
    private const string ConnectionFailureState = "08006";
    private const string RecordedAsFailedWording = "recorded as failed";
    private const string AlreadyHandledWording = "was already handled";

    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime MailDate = new(2026, 11, 26, 17, 30, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly FailedListFilter AllFailed = new() { PageSize = ListPaging.MaxPageSize };

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());
    private FakeSourceReader _reader = null!;
    private FakeDistiller _distiller = null!;
    private DistillDbContext _context = null!;
    private PoisonMailMessageRepository _messages = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _reader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        _context = TestDatabase.CreateContext();
        _context.SourceAccounts.Add(new SourceAccount
        {
            Id = MailAccount, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = _protector.Protect(MailboxPassword), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        await _context.SaveChangesAsync();
        _messages = new PoisonMailMessageRepository(new MessageRepository(_context));
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task A_mail_whose_reference_the_database_refuses_is_skipped_at_the_third_pass_and_the_mails_behind_it_are_noted()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(FirstUid), Mail(PoisonUid), Mail(BehindUid), Mail(LastUid)];
        _messages.PoisonedExternalIds.Add(ExternalOf(PoisonUid));
        var pipeline = CreatePipeline();

        for (var pass = 1; pass < PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);

            var account = await ReadAccountAsync();
            account.LastSeenUid.ShouldBeNull();
            account.LastError.ShouldBe(nameof(MessageStorageException));
            account.FailingMailExternalId.ShouldBe(ExternalOf(PoisonUid));
            account.FailingMailPasses.ShouldBe(pass);
            (await RefOfAsync(PoisonUid)).ShouldBeNull();
            _distiller.DistilledUids.ShouldNotContain(BehindUid);
        }

        _distiller.DistilledUids.Clear();
        await pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.DistilledUids.ShouldBe([BehindUid, LastUid]);
        var skipped = await StateShouldBeAsync(PoisonUid, ProcessingState.Failed);
        skipped.Subject.ShouldBeEmpty();
        skipped.SenderName.ShouldBeEmpty();
        skipped.SenderAddress.ShouldBeEmpty();
        await using (var check = TestDatabase.CreateContext())
        {
            (await check.MessageNotes.CountAsync(note => note.MessageRefId == skipped.Id)).ShouldBe(0);
            var failed = await new MessageRepository(check).ListFailedAsync(AllFailed, CancellationToken.None);
            failed.Items.Select(item => item.MessageRefId).ShouldBe([skipped.Id]);
        }

        var afterSkip = await ReadAccountAsync();
        afterSkip.LastSeenUid.ShouldBe(LastUid);
        afterSkip.LastError.ShouldBe(SourceAccountErrors.MailSkippedAfterFailedPasses);
        afterSkip.FailingMailExternalId.ShouldBeNull();
        afterSkip.FailingMailPasses.ShouldBe(0);

        await pipeline.RunOnceAsync(CancellationToken.None);

        (await ReadAccountAsync()).LastError.ShouldBeNull();
        _messages.RefusedAdds.ShouldBe(PipelineDefaults.MaxFailedPassesPerMail + HeaderWriteAtTheSkip);
    }

    [Test]
    public async Task A_poison_mail_whose_header_data_can_be_stored_is_listed_with_its_sender_subject_date_and_external_id()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid) with { ReceivedUtc = MailDate }, Mail(LastUid)];
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = new FormatException();
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        var item = (await FailedItemsAsync()).ShouldHaveSingleItem();
        (item.SenderName, item.SenderAddress, item.Subject, item.ReceivedUtc, item.Platform)
            .ShouldBe(("Anna", "anna@example.org", $"Subject {PoisonUid}", MailDate, MessagePlatform.Mail));
        (item.ExternalId, item.FailureReason, item.Attempts)
            .ShouldBe((ExternalOf(PoisonUid), MessageFailureReason.SkippedAfterFailedPasses, PipelineDefaults.MaxFailedPassesPerMail));
    }

    [Test]
    public async Task A_skipped_mail_whose_header_data_can_be_stored_has_no_message_id_because_it_never_gets_a_note()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid) with { InternetMessageId = "<skipped-marker@example.org>" }, Mail(LastUid)];
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = new FormatException();
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        var skipped = await StateShouldBeAsync(PoisonUid, ProcessingState.Failed);
        skipped.Subject.ShouldBe($"Subject {PoisonUid}");
        skipped.InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task A_mail_already_captured_with_its_message_id_drops_it_when_it_is_skipped_after_failed_passes()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid) with { InternetMessageId = "<captured-marker@example.org>" }, Mail(LastUid)];
        var usage = Substitute.For<ILlmUsageRepository>();
        usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(0);
        usage.AddAsync(default, default, default, default).ReturnsForAnyArgs(
            Task.FromException(UsageRefused(Postgres(UniqueViolationState))));
        var pipeline = CreatePipeline(usage: usage);

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);

            var stored = await RefOfAsync(PoisonUid);
            stored.ShouldNotBeNull();
            stored.InternetMessageId.ShouldBe(pass < PipelineDefaults.MaxFailedPassesPerMail ? "<captured-marker@example.org>" : null);
        }

        (await StateShouldBeAsync(PoisonUid, ProcessingState.Failed)).FailureReason.ShouldBe(MessageFailureReason.SkippedAfterFailedPasses);
    }

    [Test]
    public async Task A_skipped_mail_in_the_bare_form_has_no_message_id()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid) with { InternetMessageId = "<bare-marker@example.org>" }, Mail(LastUid)];
        _messages.PoisonedExternalIds.Add(ExternalOf(PoisonUid));
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        (await StateShouldBeAsync(PoisonUid, ProcessingState.Failed)).InternetMessageId.ShouldBeNull();
    }

    [Test]
    public async Task A_poison_mail_whose_header_data_is_refused_too_falls_back_to_the_bare_form_and_is_still_listed()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid) with { ReceivedUtc = MailDate }, Mail(LastUid)];
        _messages.PoisonedExternalIds.Add(ExternalOf(PoisonUid));
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        var item = (await FailedItemsAsync()).ShouldHaveSingleItem();
        (item.SenderName, item.SenderAddress, item.Subject, item.ReceivedUtc).ShouldBe((string.Empty, string.Empty, string.Empty, MailDate));
        (item.ExternalId, item.FailureReason).ShouldBe((ExternalOf(PoisonUid), MessageFailureReason.SkippedAfterFailedPasses));
        _distiller.DistilledUids.ShouldBe([LastUid]);
    }

    [Test]
    public async Task A_skipped_mail_whose_received_time_is_not_utc_is_recorded_bare_with_the_time_of_the_skip()
    {
        var notUtc = DateTime.SpecifyKind(MailDate, DateTimeKind.Unspecified);
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid) with { ReceivedUtc = notUtc }, Mail(LastUid)];
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = new FormatException();
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        var item = (await FailedItemsAsync()).ShouldHaveSingleItem();
        (item.Subject, item.ReceivedUtc, item.FailureReason).ShouldBe((string.Empty, Now, MessageFailureReason.SkippedAfterFailedPasses));
        (await ReadAccountAsync()).LastSeenUid.ShouldBe(LastUid);
    }

    [Test]
    public async Task A_mail_with_a_platform_its_mailbox_cannot_carry_is_listed_with_its_header_data_under_the_mail_platform()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid) with { Platform = MessagePlatform.Slack }, Mail(LastUid)];
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        var item = (await FailedItemsAsync()).ShouldHaveSingleItem();
        (item.SenderName, item.Subject, item.Platform, item.FailureReason)
            .ShouldBe(("Anna", $"Subject {PoisonUid}", MessagePlatform.Mail, MessageFailureReason.SkippedAfterFailedPasses));
    }

    [Test]
    public async Task A_mail_already_captured_whose_later_step_fails_with_a_constraint_error_is_marked_skipped_with_its_header_data()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid) with { ReceivedUtc = MailDate }, Mail(LastUid)];
        var usage = Substitute.For<ILlmUsageRepository>();
        usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(0);
        usage.AddAsync(default, default, default, default).ReturnsForAnyArgs(
            Task.FromException(UsageRefused(Postgres(UniqueViolationState))));
        var pipeline = CreatePipeline(usage: usage);

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        var item = (await FailedItemsAsync()).ShouldHaveSingleItem();
        (item.Subject, item.ReceivedUtc, item.FailureReason, item.Attempts)
            .ShouldBe(($"Subject {PoisonUid}", MailDate, MessageFailureReason.SkippedAfterFailedPasses, PipelineDefaults.MaxFailedPassesPerMail));
    }

    private static async Task<IReadOnlyList<FailedMessageItem>> FailedItemsAsync()
    {
        await using var check = TestDatabase.CreateContext();
        return (await new MessageRepository(check).ListFailedAsync(AllFailed, CancellationToken.None)).Items;
    }

    [Test]
    public async Task Two_different_poison_mails_are_each_counted_on_their_own()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(FirstUid), Mail(PoisonUid), Mail(SecondPoisonUid), Mail(LastUid)];
        _messages.PoisonedExternalIds.Add(ExternalOf(PoisonUid));
        _messages.PoisonedExternalIds.Add(ExternalOf(SecondPoisonUid));
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        await StateShouldBeAsync(PoisonUid, ProcessingState.Failed);
        (await RefOfAsync(SecondPoisonUid)).ShouldBeNull();
        var afterFirst = await ReadAccountAsync();
        afterFirst.FailingMailExternalId.ShouldBe(ExternalOf(SecondPoisonUid));
        afterFirst.FailingMailPasses.ShouldBe(1);

        for (var pass = 2; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        await StateShouldBeAsync(SecondPoisonUid, ProcessingState.Failed);
        _distiller.DistilledUids.ShouldContain(LastUid);
        var afterSecond = await ReadAccountAsync();
        afterSecond.LastSeenUid.ShouldBe(LastUid);
        afterSecond.FailingMailPasses.ShouldBe(0);
    }

    [Test]
    public async Task A_success_on_the_counted_mail_resets_its_count()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid), Mail(LastUid)];
        _messages.PoisonedExternalIds.Add(ExternalOf(PoisonUid));
        var pipeline = CreatePipeline();
        await pipeline.RunOnceAsync(CancellationToken.None);
        await pipeline.RunOnceAsync(CancellationToken.None);
        _messages.PoisonedExternalIds.Clear();

        await pipeline.RunOnceAsync(CancellationToken.None);

        var account = await ReadAccountAsync();
        account.FailingMailExternalId.ShouldBeNull();
        account.FailingMailPasses.ShouldBe(0);
        account.LastSeenUid.ShouldBe(LastUid);
        await StateShouldBeAsync(PoisonUid, ProcessingState.Distilled);
    }

    [Test]
    public async Task The_count_survives_a_restart()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid), Mail(LastUid)];
        _messages.PoisonedExternalIds.Add(ExternalOf(PoisonUid));

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await _context.DisposeAsync();
            _context = TestDatabase.CreateContext();
            var restarted = new PoisonMailMessageRepository(new MessageRepository(_context));
            restarted.PoisonedExternalIds.Add(ExternalOf(PoisonUid));
            await CreatePipeline(restarted).RunOnceAsync(CancellationToken.None);
        }

        await StateShouldBeAsync(PoisonUid, ProcessingState.Failed);
        (await ReadAccountAsync()).LastSeenUid.ShouldBe(LastUid);
        _distiller.DistilledUids.ShouldBe([LastUid]);
    }

    [Test]
    public async Task A_lost_database_connection_on_every_reference_write_for_three_passes_counts_nothing_and_skips_nothing()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(FirstUid), Mail(PoisonUid), Mail(LastUid)];
        var outage = true;
        var messages = Substitute.For<IMessageRepository>();
        messages.FindRefAsync(default, default!, default).ReturnsForAnyArgs(call =>
            _messages.FindRefAsync(call.ArgAt<Guid>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2)));
        messages.AddRefAsync(default!, default).ReturnsForAnyArgs(call => outage
            ? Task.FromException(Stored(Postgres(ConnectionFailureState)))
            : _messages.AddRefAsync(call.ArgAt<MessageRef>(0), call.ArgAt<CancellationToken>(1)));
        messages.SaveStateAsync(default!, default, default).ReturnsForAnyArgs(call => outage
            ? Task.FromException(Stored(Postgres(ConnectionFailureState)))
            : _messages.SaveStateAsync(call.ArgAt<MessageRef>(0), call.ArgAt<MessageNote?>(1), call.ArgAt<CancellationToken>(2)));
        messages.ListUncheckedBulkAsync(default, default, default!, default, default).ReturnsForAnyArgs(call =>
            _messages.ListUncheckedBulkAsync(
                call.ArgAt<Guid>(0), call.ArgAt<int>(1), call.ArgAt<IReadOnlyCollection<Guid>>(2), call.ArgAt<int>(3),
                call.ArgAt<CancellationToken>(4)));
        messages.When(repository => repository.DiscardUnsavedChanges()).Do(_ => _messages.DiscardUnsavedChanges());
        var pipeline = CreatePipeline(messages);

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);

            var account = await ReadAccountAsync();
            account.LastError.ShouldBe(nameof(MessageStorageException));
            account.LastSeenUid.ShouldBeNull();
            account.FailingMailExternalId.ShouldBeNull();
            account.FailingMailPasses.ShouldBe(0);
            await using var check = TestDatabase.CreateContext();
            (await check.MessageRefs.CountAsync()).ShouldBe(0);
        }

        outage = false;
        await pipeline.RunOnceAsync(CancellationToken.None);

        _distiller.DistilledUids.ShouldBe([FirstUid, PoisonUid, LastUid]);
        await using var after = TestDatabase.CreateContext();
        (await after.MessageRefs.CountAsync(reference => reference.State == ProcessingState.Failed)).ShouldBe(0);
        var recovered = await ReadAccountAsync();
        recovered.LastSeenUid.ShouldBe(LastUid);
        recovered.LastError.ShouldBeNull();
        recovered.FailingMailExternalId.ShouldBeNull();
        recovered.FailingMailPasses.ShouldBe(0);
    }

    [Test]
    public async Task A_cancellation_of_the_pass_itself_in_the_middle_of_a_mail_ends_the_pass_before_any_counting()
    {
        await SeedAccountAsync(FirstUid, ExternalOf(PoisonUid), PipelineDefaults.MaxFailedPassesPerMail - 1);
        _reader.MessagesByAccount[MailAccount] = [Mail(FirstUid), Mail(PoisonUid), Mail(LastUid)];
        using var stopping = new CancellationTokenSource();
        var usage = Substitute.For<ILlmUsageRepository>();
        usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(0);
        usage.AddAsync(default, default, default, default).ReturnsForAnyArgs(_ =>
        {
            stopping.Cancel();
            return Task.FromException(new OperationCanceledException(stopping.Token));
        });
        var pipeline = CreatePipeline(usage: usage);

        await Should.ThrowAsync<OperationCanceledException>(() => pipeline.RunOnceAsync(stopping.Token));

        var account = await ReadAccountAsync();
        account.LastSeenUid.ShouldBe(FirstUid);
        account.FailingMailExternalId.ShouldBe(ExternalOf(PoisonUid));
        account.FailingMailPasses.ShouldBe(PipelineDefaults.MaxFailedPassesPerMail - 1);
        await StateShouldBeAsync(PoisonUid, ProcessingState.Pending);
        (await FailedItemsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancellation_that_is_not_the_pass_s_own_reaches_the_classifier_and_counts_nothing_at_the_last_pass()
    {
        await SeedAccountAsync(FirstUid, ExternalOf(PoisonUid), PipelineDefaults.MaxFailedPassesPerMail - 1);
        _reader.MessagesByAccount[MailAccount] = [Mail(FirstUid), Mail(PoisonUid), Mail(LastUid)];
        using var elsewhere = new CancellationTokenSource();
        await elsewhere.CancelAsync();
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = new TaskCanceledException("timeout", null, elsewhere.Token);
        var pipeline = CreatePipeline();

        await pipeline.RunOnceAsync(CancellationToken.None);

        var account = await ReadAccountAsync();
        (account.LastError, account.LastSeenUid).ShouldBe((nameof(TaskCanceledException), (long?)FirstUid));
        (account.FailingMailExternalId, account.FailingMailPasses).ShouldBe((ExternalOf(PoisonUid), PipelineDefaults.MaxFailedPassesPerMail - 1));
        (await RefOfAsync(PoisonUid)).ShouldBeNull();
        (await FailedItemsAsync()).ShouldBeEmpty();
        _distiller.DistilledUids.ShouldBeEmpty();
    }

    [Test]
    public async Task When_the_failed_reference_cannot_be_written_at_the_last_pass_nothing_is_skipped_and_the_count_stays()
    {
        await SeedAccountAsync(FirstUid, ExternalOf(PoisonUid), PipelineDefaults.MaxFailedPassesPerMail - 1);
        _reader.MessagesByAccount[MailAccount] = [Mail(FirstUid), Mail(PoisonUid), Mail(LastUid)];
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = new FormatException();
        _messages.ThrownOnFailedAdd = Stored(Postgres(ConnectionFailureState));
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);

            var account = await ReadAccountAsync();
            (account.LastError, account.LastSeenUid).ShouldBe((nameof(MessageStorageException), (long?)FirstUid));
            (account.FailingMailExternalId, account.FailingMailPasses)
                .ShouldBe((ExternalOf(PoisonUid), PipelineDefaults.MaxFailedPassesPerMail - 1));
            _messages.RefusedFailedAdds.ShouldBe(pass * FailedAddsPerSkip);
        }

        (await RefOfAsync(PoisonUid)).ShouldBeNull();
        (await FailedItemsAsync()).ShouldBeEmpty();
        _distiller.DistilledUids.ShouldBeEmpty();
    }

    [Test]
    public async Task A_counted_failure_whose_count_cannot_be_written_skips_nothing()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid), Mail(LastUid)];
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = new FormatException();
        var realAccounts = new SourceAccountRepository(_context);
        var accounts = Substitute.For<ISourceAccountRepository>();
        accounts.ListEnabledAsync(Arg.Any<CancellationToken>()).Returns(call => realAccounts.ListEnabledAsync(call.Arg<CancellationToken>()));
        accounts.SaveSyncStateAsync(default, default, default, default, default, default).ReturnsForAnyArgs(call =>
            realAccounts.SaveSyncStateAsync(
                call.ArgAt<Guid>(0), call.ArgAt<long?>(1), call.ArgAt<long?>(2), call.ArgAt<string?>(3), call.ArgAt<DateTime>(4),
                call.ArgAt<CancellationToken>(5)));
        accounts.SaveFailingMailAsync(default, default, default, default).ReturnsForAnyArgs(
            Task.FromException(new DbUpdateException("x", Postgres(ConnectionFailureState))));
        var pipeline = CreatePipeline(accounts: accounts);

        for (var pass = 1; pass <= SixPasses; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);

            var account = await ReadAccountAsync();
            account.LastError.ShouldBe(nameof(DbUpdateException));
            account.LastSeenUid.ShouldBeNull();
            (await RefOfAsync(PoisonUid)).ShouldBeNull();
        }

        _distiller.DistilledUids.ShouldBeEmpty();
    }

    [Test]
    public async Task A_usage_write_that_fails_in_every_pass_skips_nothing_and_loses_no_note_in_six_passes()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid), Mail(LastUid)];
        var usage = Substitute.For<ILlmUsageRepository>();
        usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(0);
        usage.AddAsync(default, default, default, default).ReturnsForAnyArgs(
            Task.FromException(UsageRefused(Postgres(DiskFullState))));
        var pipeline = CreatePipeline(usage: usage);

        for (var pass = 1; pass <= SixPasses; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);

            var account = await ReadAccountAsync();
            account.LastSeenUid.ShouldBe(LastUid);
            account.LastError.ShouldBeNull();
            account.FailingMailExternalId.ShouldBeNull();
            account.FailingMailPasses.ShouldBe(0);
        }

        await StateShouldBeAsync(PoisonUid, ProcessingState.Distilled);
        await StateShouldBeAsync(LastUid, ProcessingState.Distilled);
        _distiller.DistilledUids.ShouldBe([PoisonUid, LastUid]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(_distiller.DistilledUids.Count);
        (await check.MessageRefs.CountAsync(reference => reference.State == ProcessingState.Failed)).ShouldBe(0);
    }

    [Test]
    public async Task A_constraint_refusal_of_the_reference_is_skipped_at_the_third_pass()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid), Mail(LastUid)];
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = Stored(Postgres(UniqueViolationState));
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        await StateShouldBeAsync(PoisonUid, ProcessingState.Failed);
        _distiller.DistilledUids.ShouldBe([LastUid]);
        (await ReadAccountAsync()).LastSeenUid.ShouldBe(LastUid);
    }

    [Test]
    public async Task A_format_exception_from_this_mail_is_skipped_at_the_third_pass()
    {
        _reader.MessagesByAccount[MailAccount] = [Mail(PoisonUid), Mail(LastUid)];
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = new FormatException();
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        await StateShouldBeAsync(PoisonUid, ProcessingState.Failed);
        _distiller.DistilledUids.ShouldBe([LastUid]);
        (await ReadAccountAsync()).LastSeenUid.ShouldBe(LastUid);
    }

    [Test]
    public async Task A_deadlock_in_three_passes_skips_nothing_and_leaves_the_pass_as_before_the_skip_rule()
    {
        await SeedAccountAsync(FirstUid, ExternalOf(PoisonUid), PipelineDefaults.MaxFailedPassesPerMail - 1);
        _reader.MessagesByAccount[MailAccount] = [Mail(FirstUid), Mail(PoisonUid), Mail(LastUid)];
        _messages.ThrownOnCapture[ExternalOf(PoisonUid)] = Stored(Postgres(DeadlockState));
        var pipeline = CreatePipeline();

        for (var pass = 1; pass <= PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await pipeline.RunOnceAsync(CancellationToken.None);

            var account = await ReadAccountAsync();
            account.LastSeenUid.ShouldBe(FirstUid);
            account.LastError.ShouldBe(nameof(MessageStorageException));
            account.FailingMailExternalId.ShouldBe(ExternalOf(PoisonUid));
            account.FailingMailPasses.ShouldBe(PipelineDefaults.MaxFailedPassesPerMail - 1);
            (await RefOfAsync(PoisonUid)).ShouldBeNull();
        }

        _distiller.DistilledUids.ShouldBeEmpty();
    }

    [Test]
    public async Task A_counted_failure_on_a_mail_already_handled_moves_past_it_without_recording_or_reporting_it_as_failed()
    {
        await SeedAccountAsync(FirstUid, ExternalOf(PoisonUid), PipelineDefaults.MaxFailedPassesPerMail - 1);
        var handled = await SeedRefAsync(PoisonUid, ProcessingState.Distilled);
        _reader.MessagesByAccount[MailAccount] = [Mail(FirstUid), Mail(PoisonUid) with { Platform = MessagePlatform.Slack }, Mail(LastUid)];
        var logs = new LogCapture();
        var pipeline = CreatePipeline(logger: new CapturingLogger<DistillPipeline>(logs));

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        var stored = await StateShouldBeAsync(PoisonUid, ProcessingState.Distilled);
        (stored.Id, stored.FailureReason, stored.Attempts).ShouldBe((handled.Id, MessageFailureReason.Other, 0));
        (await FailedItemsAsync()).ShouldBeEmpty();
        result.Failed.ShouldBe(0);
        var account = await ReadAccountAsync();
        (account.LastError, account.LastSeenUid, account.FailingMailExternalId, account.FailingMailPasses)
            .ShouldBe(((string?)null, (long?)LastUid, (string?)null, 0));
        logs.Entries.ShouldNotContain(entry => entry.Template.Contains(RecordedAsFailedWording, StringComparison.Ordinal));
        logs.Entries.ShouldContain(entry => entry.Template.Contains(AlreadyHandledWording, StringComparison.Ordinal));
        _distiller.DistilledUids.ShouldBe([LastUid]);
    }

    private async Task<MessageRef> SeedRefAsync(long uid, ProcessingState state)
    {
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = MailAccount, ExternalId = ExternalOf(uid), Platform = MessagePlatform.Mail,
            SenderName = "Anna", SenderAddress = "anna@example.org", Subject = $"Subject {uid}", ReceivedUtc = Now, State = state,
            CreatedUtc = Now,
        };
        await using var seed = TestDatabase.CreateContext();
        seed.MessageRefs.Add(reference);
        await seed.SaveChangesAsync();
        return reference;
    }

    private async Task SeedAccountAsync(long lastSeenUid, string failingExternalId, int failingPasses)
    {
        await using var seed = TestDatabase.CreateContext();
        var account = await seed.SourceAccounts.SingleAsync(candidate => candidate.Id == MailAccount);
        account.UidValidity = FakeSourceReader.UidValidity;
        account.LastSeenUid = lastSeenUid;
        account.FailingMailExternalId = failingExternalId;
        account.FailingMailPasses = failingPasses;
        await seed.SaveChangesAsync();
    }

    private static PostgresException Postgres(string sqlState) => new("x", PostgresSeverity, PostgresSeverity, sqlState);

    private static MessageStorageException Stored(Exception cause) => new(new DbUpdateException("x", cause));

    private static UsageStorageException UsageRefused(Exception cause) => new(new DbUpdateException("x", cause));

    private static SourceMessage Mail(long uid) => new(
        uid, ExternalOf(uid), "Anna", "anna@example.org", $"Subject {uid}", Now, "Body", false, MessagePlatform.Mail);

    private static string ExternalOf(long uid) => $"{FakeSourceReader.UidValidity}:{uid}";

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

    private static async Task<MessageRef> StateShouldBeAsync(long uid, ProcessingState expected)
    {
        var stored = await RefOfAsync(uid);
        stored.ShouldNotBeNull();
        stored.State.ShouldBe(expected);
        return stored;
    }

    private DistillPipeline CreatePipeline(
        IMessageRepository? messages = null, ISourceAccountRepository? accounts = null, ILlmUsageRepository? usage = null,
        ILogger<DistillPipeline>? logger = null) => new(
        accounts ?? new SourceAccountRepository(_context),
        messages ?? _messages,
        usage ?? new LlmUsageRepository(_context),
        _reader,
        new FakeChatSourceReader(),
        new ChatCursorRepository(_context),
        _distiller,
        new FakeBulkChecker(),
        new MailboxCredentialResolver(
            new SourceAccountRepository(_context),
            _protector,
            Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions()),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now),
        new FakeLlmProviderFactory(),
        new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
        logger ?? NullLogger<DistillPipeline>.Instance);
}
