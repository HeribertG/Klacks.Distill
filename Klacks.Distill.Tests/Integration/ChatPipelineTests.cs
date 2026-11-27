// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Passes over mail and Slack accounts on the real test database, with fake readers and a fake distiller.
/// </summary>
[TestFixture]
public class ChatPipelineTests
{
    private const int Budget = 1000;
    private const string SlackToken = "xoxp-1111-2222-token-marker-5f6a";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private DistillDbContext _context = null!;
    private FakeSourceReader _mailReader = null!;
    private FakeDistiller _distiller = null!;
    private FakeLlmProviderFactory _llmFactory = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _mailReader = new FakeSourceReader();
        _distiller = new FakeDistiller();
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
        result.Distilled.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync(account => account.Id == MailAccount)).LastSeenUid.ShouldBe(10);
    }

    [TestCase(SourceKind.Imap, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Imap, (SourceAuthKind)99)]
    [TestCase((SourceKind)7, SourceAuthKind.Password)]
    [TestCase(SourceKind.Slack, SourceAuthKind.Password)]
    public async Task An_account_whose_kinds_are_not_a_known_pair_is_neither_resolved_nor_read(SourceKind kind, SourceAuthKind authKind)
    {
        var account = NewMailAccount();
        account.Kind = kind;
        account.AuthKind = authKind;
        var accounts = Substitute.For<ISourceAccountRepository>();
        accounts.ListEnabledAsync(Arg.Any<CancellationToken>()).Returns([account]);
        var credentials = Substitute.For<IMailboxCredentialResolver>();
        _mailReader.MessagesByAccount[MailAccount] = [MailMessage(10)];
        var pipeline = new DistillPipeline(
            accounts, new MessageRepository(_context), new LlmUsageRepository(_context), _mailReader, _distiller, new FakeBulkChecker(),
            credentials, new FixedClock(Now), _llmFactory,
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget)),
            NullLogger<DistillPipeline>.Instance);

        await pipeline.RunOnceAsync(CancellationToken.None);

        _mailReader.ReadAccountIds.ShouldBeEmpty();
        await credentials.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
    }

    private DistillPipeline CreatePipeline(ILogger<DistillPipeline>? logger = null, EffectiveDistillSettings? settings = null) => new(
        new SourceAccountRepository(_context),
        new MessageRepository(_context),
        new LlmUsageRepository(_context),
        _mailReader,
        _distiller,
        new FakeBulkChecker(),
        new MailboxCredentialResolver(
            new SourceAccountRepository(_context),
            _protector,
            Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now),
        _llmFactory,
        new FixedDistillSettingsProvider(settings ?? new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget)),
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

    private static SourceMessage MailMessage(long uid) => new(
        uid, $"{FakeSourceReader.UidValidity}:{uid}", "Anna", "anna@example.org", $"Subject {uid}", Now, "Body", false, MessagePlatform.Mail);
}
