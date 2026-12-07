// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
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
/// The service verdict in the real mail pass (design D14, D17): a forged GitHub mail gets the warning note without any model call,
/// also with no model and with a budget of 0, and stores no Message-ID; a verified notification is never bulk-checked; another
/// verified GitHub sender and an unverifiable claim take today's path, the claim counted. The verdict is decided once: a waiting
/// reference keeps it when the mail is delivered again under another table. A topmost field that reports no result at all
/// (<c>none</c>, with or without an authserv-id) never makes a mail genuine or forged, whatever stands below it.
/// </summary>
[TestFixture]
public class ServiceMailPipelineTests
{
    private const int Budget = 1000;
    private const int NoBudget = 0;
    private const string MailboxPassword = "mailbox-secret-3c9d";
    private const long Uid = 10;
    private const string NoResultWithoutId = "Authentication-Results: none";
    private const string NoResultWithGmailId = "Authentication-Results: mx.google.com; none";

    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly IReadOnlyList<TrustedVerdictProvider> TestRows =
        [new TrustedVerdictProvider(AuthenticityFixtures.GmailHost, AuthenticityFixtures.GmailId, AuthenticityFixtures.GmailId, null, "test")];

    private static readonly IReadOnlyList<TrustedVerdictProvider> MicrosoftTestRows =
    [
        new TrustedVerdictProvider(
            AuthenticityFixtures.MicrosoftHost, null, AuthenticityFixtures.MicrosoftArcId, AuthenticityFixtures.MicrosoftFailReason, "test"),
    ];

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
        await AddAccountAsync(AuthenticityFixtures.GmailHost);
    }

    [TestCase(true, Budget)]
    [TestCase(false, Budget)]
    [TestCase(true, NoBudget)]
    public async Task A_forged_github_mail_gets_the_warning_note_without_any_model(bool modelConfigured, int budget)
    {
        _llm.Configured = modelConfigured;
        Deliver(AuthenticityFixtures.GmailForged, "GitHub <notifications@github.com>");

        var result = await RunAsync(TestRows, budget);

        result.ServiceWarnings.ShouldBe(1);
        result.ServiceUnverified.ShouldBe(0);
        _distiller.DistilledUids.ShouldBeEmpty();
        _bulk.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.State.ShouldBe(ProcessingState.Distilled);
        reference.ServiceKey.ShouldBe(KnownServices.GitHubKey);
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Failed);
        reference.InternetMessageId.ShouldBeNull();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        note.Topic.ShouldBe("Fraud attempt: someone is pretending to be GitHub.");
        note.GistKind.ShouldBe(NoteGistKind.Template);
        note.WithoutAi.ShouldBeTrue();
        note.ExpectedAction.ShouldBeNull();
        note.Deadline.ShouldBeNull();
        note.Importance.ShouldBe(ServiceWarningDefaults.Importance);
    }

    [TestCase("messages-noreply@linkedin.com", "linkedin.com", "LinkedIn", KnownServices.LinkedInKey)]
    [TestCase("noreply@redditmail.com", "redditmail.com", "Reddit", KnownServices.RedditKey)]
    public async Task A_forged_platform_mail_is_stored_as_plain_mail_with_the_warning(
        string sender, string domain, string displayName, string key)
    {
        Deliver(AuthenticityFixtures.GmailForgedFor(domain), $"{displayName} <{sender}>");

        var result = await RunAsync(TestRows, Budget);

        result.ServiceWarnings.ShouldBe(1);
        _distiller.DistilledUids.ShouldBeEmpty();
        _bulk.CheckedUids.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Failed);
        reference.ServiceKey.ShouldBe(key);
        reference.Platform.ShouldBe(MessagePlatform.Mail);
        reference.InternetMessageId.ShouldBeNull();
        (await check.MessageNotes.AsNoTracking().SingleAsync()).Topic.ShouldBe($"Fraud attempt: someone is pretending to be {displayName}.");
    }

    [TestCase("messages-noreply@linkedin.com", "linkedin.com", "LinkedIn", MessagePlatform.LinkedIn, KnownServices.LinkedInKey)]
    [TestCase("noreply@redditmail.com", "redditmail.com", "Reddit", MessagePlatform.Reddit, KnownServices.RedditKey)]
    public async Task A_verified_platform_mail_keeps_its_platform(
        string sender, string domain, string displayName, MessagePlatform platform, string key)
    {
        Deliver(AuthenticityFixtures.GmailPassFor(domain), $"{displayName} <{sender}>");

        var result = await RunAsync(TestRows, Budget);

        result.ServiceUnverified.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Verified);
        reference.ServiceKey.ShouldBe(key);
        reference.Platform.ShouldBe(platform);
    }

    [TestCase("messages-noreply@linkedin.com", "linkedin.com", "LinkedIn", MessagePlatform.LinkedIn)]
    [TestCase("noreply@redditmail.com", "redditmail.com", "Reddit", MessagePlatform.Reddit)]
    public async Task An_unverifiable_platform_mail_keeps_its_platform_and_is_counted_unverified(
        string sender, string domain, string displayName, MessagePlatform platform)
    {
        Deliver(AuthenticityFixtures.GmailPassFor(domain), $"{displayName} <{sender}>");

        var result = await RunAsync(null, Budget);

        result.ServiceUnverified.ShouldBe(1);
        result.ServiceWarnings.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.None);
        reference.ServiceKey.ShouldBeNull();
        reference.Platform.ShouldBe(platform);
    }

    [Test]
    public async Task A_verified_github_notification_is_never_bulk_checked_and_is_distilled()
    {
        Deliver(AuthenticityFixtures.GmailPass, $"GitHub <{AuthenticityFixtures.NotificationSender}>");

        var result = await RunAsync(TestRows, Budget);

        _bulk.CheckedUids.ShouldBeEmpty();
        _distiller.DistilledUids.ShouldBe([Uid]);
        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Verified);
        reference.ServiceKey.ShouldBe(KnownServices.GitHubKey);
        reference.InternetMessageId.ShouldNotBeNull();
    }

    [Test]
    public async Task A_verified_mail_from_another_github_address_takes_the_bulk_check_as_before()
    {
        Deliver(AuthenticityFixtures.GmailPass, $"GitHub <{AuthenticityFixtures.OtherGitHubSender}>");

        await RunAsync(TestRows, Budget);

        _bulk.CheckedUids.ShouldBe([Uid]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().SingleAsync()).ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Verified);
    }

    [Test]
    public async Task A_github_mail_without_a_provider_field_is_an_ordinary_mail_and_is_counted_unverified()
    {
        Deliver([], $"GitHub <{AuthenticityFixtures.NotificationSender}>");

        var result = await RunAsync(TestRows, Budget);

        result.ServiceUnverified.ShouldBe(1);
        result.ServiceWarnings.ShouldBe(0);
        _bulk.CheckedUids.ShouldBe([Uid]);
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.None);
        reference.ServiceKey.ShouldBeNull();
    }

    [Test]
    public async Task On_a_host_without_a_row_even_a_forged_mail_is_an_ordinary_unverified_mail()
    {
        await ResetWithHostAsync("imap.example.org");
        Deliver(AuthenticityFixtures.GmailForged, "GitHub <notifications@github.com>");

        var result = await RunAsync(TestRows, Budget);

        result.ServiceWarnings.ShouldBe(0);
        result.ServiceUnverified.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().SingleAsync()).ServiceAuthenticity.ShouldBe(ServiceAuthenticity.None);
    }

    [Test]
    public async Task With_the_shipped_empty_table_no_mail_is_verified_or_forged()
    {
        Deliver(AuthenticityFixtures.GmailForged, "GitHub <notifications@github.com>");

        var result = await RunAsync(null, Budget);

        result.ServiceWarnings.ShouldBe(0);
        result.ServiceUnverified.ShouldBe(1);
    }

    [Test]
    public async Task A_mail_that_claims_no_service_counts_nowhere()
    {
        Deliver(AuthenticityFixtures.GmailPass, "Anna <anna@example.org>");

        var result = await RunAsync(TestRows, Budget);

        result.ServiceUnverified.ShouldBe(0);
        result.ServiceWarnings.ShouldBe(0);
    }

    [Test]
    public async Task A_waiting_reference_keeps_the_verdict_of_its_capture_when_the_mail_comes_again()
    {
        _llm.Configured = false;
        Deliver(AuthenticityFixtures.GmailPass, $"GitHub <{AuthenticityFixtures.NotificationSender}>");
        var first = await RunAsync(TestRows, Budget);
        first.SkippedNoLlm.ShouldBe(1);

        _llm.Configured = true;
        var second = await RunAsync([], Budget);

        second.ServiceUnverified.ShouldBe(0);
        _bulk.CheckedUids.ShouldBeEmpty();
        _distiller.DistilledUids.ShouldBe([Uid]);
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Verified);
        reference.State.ShouldBe(ProcessingState.Distilled);
    }

    [TestCase(NoResultWithoutId, nameof(AuthenticityFixtures.GmailForged))]
    [TestCase(NoResultWithoutId, nameof(AuthenticityFixtures.GmailPass))]
    [TestCase(NoResultWithGmailId, nameof(AuthenticityFixtures.GmailForged))]
    [TestCase(NoResultWithGmailId, nameof(AuthenticityFixtures.GmailPass))]
    [TestCase(NoResultWithGmailId, null)]
    public async Task A_topmost_field_without_any_result_never_verifies_or_warns_under_a_gmail_row(string topmost, string? below)
    {
        Deliver([topmost, .. Block(below)], $"GitHub <{AuthenticityFixtures.NotificationSender}>");

        var result = await RunAsync(TestRows, Budget);

        await AssertOrdinaryUnverifiedAsync(result);
    }

    [TestCase(NoResultWithoutId, nameof(AuthenticityFixtures.MicrosoftForged))]
    [TestCase(NoResultWithoutId, nameof(AuthenticityFixtures.MicrosoftPass))]
    [TestCase(NoResultWithoutId, null)]
    [TestCase(NoResultWithGmailId, nameof(AuthenticityFixtures.MicrosoftForged))]
    [TestCase(NoResultWithGmailId, nameof(AuthenticityFixtures.MicrosoftPass))]
    public async Task A_topmost_field_without_any_result_never_verifies_or_warns_under_a_microsoft_row(string topmost, string? below)
    {
        await ResetWithHostAsync(AuthenticityFixtures.MicrosoftHost);
        Deliver([topmost, .. Block(below)], $"GitHub <{AuthenticityFixtures.NotificationSender}>");

        var result = await RunAsync(MicrosoftTestRows, Budget);

        await AssertOrdinaryUnverifiedAsync(result);
    }

    [Test]
    public async Task A_forged_service_mail_already_read_gets_its_warning_note_with_the_read_state()
    {
        Deliver(AuthenticityFixtures.GmailForged, "GitHub <notifications@github.com>");
        var delivered = _reader.MessagesByAccount[MailAccount];
        delivered[0] = delivered[0] with { ReadStateAtCapture = SourceReadState.Read };

        var result = await RunAsync(TestRows, Budget);

        result.ServiceWarnings.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        note.SourceReadState.ShouldBe(SourceReadState.Read);
        note.SourceReadUtc.ShouldBe(note.CreatedUtc);
    }

    private static async Task AssertOrdinaryUnverifiedAsync(PipelineRunResult result)
    {
        result.ServiceWarnings.ShouldBe(0);
        result.ServiceUnverified.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.None);
        reference.ServiceKey.ShouldBeNull();
    }

    private static string[] Block(string? name) => name switch
    {
        nameof(AuthenticityFixtures.GmailForged) => AuthenticityFixtures.GmailForged,
        nameof(AuthenticityFixtures.GmailPass) => AuthenticityFixtures.GmailPass,
        nameof(AuthenticityFixtures.MicrosoftForged) => AuthenticityFixtures.MicrosoftForged,
        nameof(AuthenticityFixtures.MicrosoftPass) => AuthenticityFixtures.MicrosoftPass,
        _ => [],
    };

    private void Deliver(string[] authenticationLines, string from)
    {
        var mime = RawMail.Load(AuthenticityFixtures.Mail(from, authenticationLines));
        _reader.MessagesByAccount[MailAccount] = [ImapMessageMapper.Map(mime, FakeSourceReader.UidValidity, (uint)Uid)];
    }

    private async Task<PipelineRunResult> RunAsync(IReadOnlyList<TrustedVerdictProvider>? rows, int budget)
    {
        await using var context = TestDatabase.CreateContext();
        return await CreatePipeline(context, rows, budget).RunOnceAsync(CancellationToken.None);
    }

    private static async Task AddAccountAsync(string host)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = MailAccount, DisplayName = "Mail", Host = host, Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = Protector.Protect(MailboxPassword), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    private static async Task ResetWithHostAsync(string host)
    {
        await TestDatabase.ResetAsync();
        await AddAccountAsync(host);
    }

    private DistillPipeline CreatePipeline(DistillDbContext context, IReadOnlyList<TrustedVerdictProvider>? rows, int budget) => new(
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
        new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, budget, StartGreetingMode.Model)),
        NullLogger<DistillPipeline>.Instance,
        verdictProviders: rows);
}
