// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Mail;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Domain;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Sender block rules in the real mail pass (F38): a held-back mail gets no reference, no note, no bulk check and no model call and
/// counts one hit; a subject phrase narrows the rule; a forged sender always gets its warning note; a stored bulk mail and a waiting
/// reference of a blocked sender end as checked bulk, excluded from AI, without any model; rules that cannot be read end the pass
/// before any mail is read, and a hit that cannot be counted never stops the pass.
/// </summary>
[TestFixture]
public class SenderBlockPipelineTests
{
    private const int Budget = 1000;
    private const string MailboxPassword = "mailbox-secret-8e1f";
    private const string JobsAddress = "jobs-listings@linkedin.com";
    private const string ContactAddress = "anna@example.org";

    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly IReadOnlyList<TrustedVerdictProvider> TestRows =
        [new TrustedVerdictProvider(AuthenticityFixtures.GmailHost, AuthenticityFixtures.GmailId, AuthenticityFixtures.GmailId, null, "test")];

    private FakeSourceReader _reader = null!;
    private FakeDistiller _distiller = null!;
    private FakeBulkChecker _bulk = null!;
    private FakeLlmProviderFactory _llm = null!;

    private static DataProtectionSecretProtector Protector { get; } = new(new EphemeralDataProtectionProvider());

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _reader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        _bulk = new FakeBulkChecker();
        _llm = new FakeLlmProviderFactory();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = MailAccount, DisplayName = "Mail", Host = AuthenticityFixtures.GmailHost, Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = Protector.Protect(MailboxPassword), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_mail_of_a_blocked_address_gets_no_reference_no_note_and_no_model_and_counts_a_hit(bool isBulk)
    {
        var rule = await AddRuleAsync(JobsAddress);
        Deliver(Message(1, JobsAddress, "New jobs for you", isBulk), Message(2, ContactAddress, "Lunch?"));

        await RunAsync();

        _distiller.DistilledUids.ShouldBe([2L]);
        _bulk.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().Select(reference => reference.SenderAddress).ToListAsync()).ShouldBe([ContactAddress]);
        var stored = await check.SenderBlockRules.AsNoTracking().SingleAsync(row => row.Id == rule.Id);
        stored.HitCount.ShouldBe(1);
        stored.LastHitUtc.ShouldBe(Now);
    }

    [Test]
    public async Task The_address_is_compared_without_letter_case_and_another_address_of_the_domain_passes()
    {
        await AddRuleAsync(JobsAddress);
        Deliver(Message(1, "Jobs-Listings@LinkedIn.com", "Jobs"), Message(2, "messages-noreply@linkedin.com", "Anna wrote you"));

        await RunAsync();

        _distiller.DistilledUids.ShouldBe([2L]);
    }

    [Test]
    public async Task A_whole_domain_rule_holds_back_every_address_of_the_domain()
    {
        await AddRuleAsync("linkedin.com", SenderBlockScope.Domain);
        Deliver(Message(1, JobsAddress, "Jobs"), Message(2, "messages-noreply@linkedin.com", "Anna wrote you"), Message(3, ContactAddress, "Hi"));

        await RunAsync();

        _distiller.DistilledUids.ShouldBe([3L]);
    }

    [Test]
    public async Task A_subject_phrase_holds_back_only_the_mails_whose_subject_contains_it()
    {
        await AddRuleAsync(JobsAddress, phrase: "jobangebot");
        Deliver(Message(1, JobsAddress, "Neues Jobangebot"), Message(2, JobsAddress, "Your account"));

        await RunAsync();

        _distiller.DistilledUids.ShouldBe([2L]);
    }

    [Test]
    public async Task A_forged_sender_still_gets_its_warning_note_whatever_the_rules_say()
    {
        await AddRuleAsync("messages-noreply@linkedin.com");
        await AddRuleAsync("linkedin.com", SenderBlockScope.Domain);
        var mime = RawMail.Load(AuthenticityFixtures.Mail(
            "LinkedIn <messages-noreply@linkedin.com>", AuthenticityFixtures.GmailForgedFor("linkedin.com")));
        _reader.MessagesByAccount[MailAccount] = [ImapMessageMapper.Map(mime, FakeSourceReader.UidValidity, 1u)];

        var result = await RunAsync();

        result.ServiceWarnings.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.AsNoTracking().SingleAsync()).Topic.ShouldBe("Fraud attempt: someone is pretending to be LinkedIn.");
        (await check.SenderBlockRules.AsNoTracking().SumAsync(row => row.HitCount)).ShouldBe(0);
    }

    [Test]
    public async Task A_stored_bulk_mail_of_a_blocked_sender_is_never_checked_again_and_ends_checked()
    {
        var stored = await StoreRefAsync(5, ProcessingState.Bulk);
        await AddRuleAsync(JobsAddress);
        Deliver();

        await RunAsync();

        _bulk.CheckedUids.ShouldBeEmpty();
        _distiller.DistilledUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync(row => row.Id == stored);
        reference.State.ShouldBe(ProcessingState.Bulk);
        reference.BulkPreChecked.ShouldBeTrue();
        reference.BulkPromoted.ShouldBeFalse();
        reference.InternetMessageId.ShouldBeNull();
        reference.ExcludedFromAi.ShouldBeTrue();
        (await check.SenderBlockRules.AsNoTracking().SingleAsync()).HitCount.ShouldBe(1);
    }

    [Test]
    public async Task A_waiting_reference_of_a_blocked_sender_delivered_again_ends_as_checked_bulk_without_a_note()
    {
        var stored = await StoreRefAsync(7, ProcessingState.Pending);
        await AddRuleAsync(JobsAddress);
        Deliver(Message(7, JobsAddress, "New jobs for you"));

        await RunAsync();

        _distiller.DistilledUids.ShouldBeEmpty();
        _bulk.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().SingleAsync(row => row.Id == stored)).State.ShouldBe(ProcessingState.Bulk);
        (await check.MessageNotes.AsNoTracking().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Rules_that_cannot_be_read_end_the_pass_before_any_mail_reaches_a_model()
    {
        var failing = Substitute.For<ISenderBlockRuleRepository>();
        failing.ListAsync(Arg.Any<CancellationToken>()).Returns<Task<IReadOnlyList<SenderBlockRule>>>(_ => throw new InvalidOperationException("down"));
        Deliver(Message(1, JobsAddress, "New jobs for you"));

        await Should.ThrowAsync<InvalidOperationException>(() => RunAsync(failing));

        _distiller.DistilledUids.ShouldBeEmpty();
        _bulk.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_hit_that_cannot_be_counted_still_holds_the_mail_back_and_the_pass_goes_on()
    {
        var rule = new SenderBlockRule { Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Sender = JobsAddress, CreatedUtc = Now };
        var rules = Substitute.For<ISenderBlockRuleRepository>();
        rules.ListAsync(Arg.Any<CancellationToken>()).Returns(new List<SenderBlockRule> { rule });
        rules.RecordHitAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(_ => throw new InvalidOperationException("down"));
        Deliver(Message(1, JobsAddress, "New jobs for you"), Message(2, ContactAddress, "Lunch?"));

        await RunAsync(rules);

        _distiller.DistilledUids.ShouldBe([2L]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().Select(reference => reference.SenderAddress).ToListAsync()).ShouldBe([ContactAddress]);
    }

    private void Deliver(params SourceMessage[] messages) => _reader.MessagesByAccount[MailAccount] = [.. messages];

    private static SourceMessage Message(long uid, string address, string subject, bool isBulk = false) => new(
        uid, $"{FakeSourceReader.UidValidity}:{uid}", "Sender", address, subject, Now, "Body", isBulk, MessagePlatform.Mail);

    private static async Task<SenderBlockRule> AddRuleAsync(
        string sender, SenderBlockScope scope = SenderBlockScope.Address, string? phrase = null)
    {
        var rule = new SenderBlockRule
        {
            Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Scope = scope, Sender = sender, SubjectPhrase = phrase, CreatedUtc = Now,
        };
        await using var context = TestDatabase.CreateContext();
        context.SenderBlockRules.Add(rule);
        await context.SaveChangesAsync();
        return rule;
    }

    private static async Task<Guid> StoreRefAsync(long uid, ProcessingState state)
    {
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = MailAccount, ExternalId = $"{FakeSourceReader.UidValidity}:{uid}",
            Platform = MessagePlatform.Mail, SenderName = "Jobs", SenderAddress = JobsAddress, Subject = "New jobs for you",
            ReceivedUtc = Now.AddHours(-1), State = state, CreatedUtc = Now.AddHours(-1), InternetMessageId = "<jobs-1@linkedin.com>",
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        await context.SaveChangesAsync();
        return reference.Id;
    }

    private async Task<PipelineRunResult> RunAsync(ISenderBlockRuleRepository? rules = null)
    {
        await using var context = TestDatabase.CreateContext();
        return await CreatePipeline(context, rules ?? new SenderBlockRuleRepository(context)).RunOnceAsync(CancellationToken.None);
    }

    private DistillPipeline CreatePipeline(DistillDbContext context, ISenderBlockRuleRepository rules) => new(
        new SourceAccountRepository(context),
        new MessageRepository(context),
        new LlmUsageRepository(context),
        _reader,
        new FakeChatSourceReader(),
        new ChatCursorRepository(context),
        _distiller,
        _bulk,
        new MailboxCredentialResolver(
            new SourceAccountRepository(context),
            Protector,
            Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions()),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now),
        _llm,
        new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
        NullLogger<DistillPipeline>.Instance,
        verdictProviders: TestRows,
        blockRules: rules);
}
