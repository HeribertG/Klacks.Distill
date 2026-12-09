// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.Telegram;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Only the known pairs of source kind and sign-in kind are routed anywhere: every other pair, and every value no enum member has,
/// gets no credential, is never decrypted, never reaches Microsoft, Slack, Telegram or a mail server, and cannot start a Microsoft
/// sign-in. A Telegram account gets its decrypted stored secret, is tested at Telegram only (one read of its own user), and cannot start
/// a Microsoft sign-in either.
/// </summary>
[TestFixture]
public class SourceKindPairRoutingTests
{
    private const string ConfiguredClientId = "11111111-2222-3333-4444-555555555555";
    private const string ProtectedValue = "protected-value";
    private const string DecryptedMarker = "decrypted-secret-marker";
    private const string TelegramApiHash = "0123456789abcdef0123456789abcdef";
    private const int TelegramApiId = 12345;
    private const int UndefinedKind = 99;
    private const int UndefinedAuthKind = 99;

    private static readonly SourceKind[] Kinds = [SourceKind.Imap, SourceKind.Slack, SourceKind.Telegram, (SourceKind)UndefinedKind];

    private static readonly SourceAuthKind[] AuthKinds =
    [
        SourceAuthKind.Password, SourceAuthKind.MicrosoftOAuth, SourceAuthKind.SlackUserToken, SourceAuthKind.TelegramSession,
        (SourceAuthKind)UndefinedAuthKind,
    ];

    private static readonly (SourceKind Kind, SourceAuthKind AuthKind)[] KnownPairs =
    [
        (SourceKind.Imap, SourceAuthKind.Password),
        (SourceKind.Imap, SourceAuthKind.MicrosoftOAuth),
        (SourceKind.Slack, SourceAuthKind.SlackUserToken),
        (SourceKind.Telegram, SourceAuthKind.TelegramSession),
    ];

    private ISourceAccountRepository _repository = null!;
    private ISecretProtector _protector = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private ISourceConnectionTester _mailTester = null!;
    private FakeSlackTokenVerifier _verifier = null!;
    private FakeTelegram _telegram = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ISourceAccountRepository>();
        _protector = Substitute.For<ISecretProtector>();
        _protector.Unprotect(Arg.Any<string>()).Returns(DecryptedMarker);
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _mailTester = Substitute.For<ISourceConnectionTester>();
        _verifier = new FakeSlackTokenVerifier();
        _telegram = new FakeTelegram();
    }

    private static IEnumerable<TestCaseData> InvalidPairs() =>
        from kind in Kinds
        from authKind in AuthKinds
        where !KnownPairs.Contains((kind, authKind))
        select new TestCaseData(kind, authKind);

    [TestCaseSource(nameof(InvalidPairs))]
    public async Task The_resolver_gives_an_invalid_pair_no_credential_and_never_decrypts_or_asks_microsoft(
        SourceKind kind, SourceAuthKind authKind)
    {
        var resolution = await CreateResolver().ResolveAsync(Account(kind, authKind), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Unreadable);
        resolution.Credential.ShouldBeNull();
        _protector.DidNotReceiveWithAnyArgs().Unprotect(default!);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        await _repository.DidNotReceiveWithAnyArgs().FindAsync(default, default);
    }

    [TestCaseSource(nameof(InvalidPairs))]
    public async Task The_connection_test_of_an_invalid_pair_fails_without_contacting_anything(SourceKind kind, SourceAuthKind authKind)
    {
        var account = Account(kind, authKind);
        _repository.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        var result = (await CreateHandler().Handle(new TestSourceAccountConnectionCommand(account.Id), CancellationToken.None))!;

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(SourceConnectionTestKind.Failed);
        _verifier.VerifiedTokens.ShouldBeEmpty();
        _telegram.Requests.ShouldBeEmpty();
        await _mailTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        _protector.DidNotReceiveWithAnyArgs().Unprotect(default!);
    }

    [TestCaseSource(nameof(InvalidPairs))]
    public async Task An_invalid_pair_cannot_start_a_microsoft_sign_in_renewal(SourceKind kind, SourceAuthKind authKind)
    {
        var account = Account(kind, authKind);
        _repository.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        var handler = new StartMicrosoftSignInCommandHandler(
            _repository,
            _tokenClient,
            new InMemoryPendingSignInStore(),
            Options.Create(new MicrosoftSignInOptions { ClientId = ConfiguredClientId }),
            new FixedClock(DateTime.UtcNow),
            NullLogger<StartMicrosoftSignInCommandHandler>.Instance);

        var outcome = await handler.Handle(new StartMicrosoftSignInCommand(null, account.Id), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.NotMicrosoftAccount);
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
    }

    [Test]
    public async Task A_telegram_account_gets_its_decrypted_stored_secret_and_never_reaches_microsoft()
    {
        var resolution = await CreateResolver().ResolveAsync(
            Account(SourceKind.Telegram, SourceAuthKind.TelegramSession), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.Secret.ShouldBe(DecryptedMarker);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        await _repository.DidNotReceiveWithAnyArgs().FindAsync(default, default);
    }

    [Test]
    public async Task The_connection_test_of_a_telegram_account_reads_only_its_own_user_and_reaches_no_mail_server_slack_or_microsoft()
    {
        var account = Account(SourceKind.Telegram, SourceAuthKind.TelegramSession);
        account.ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture);
        account.TelegramApiId = TelegramApiId;
        _protector.Unprotect(ProtectedValue).Returns(TelegramStoredSecret.From(TelegramApiHash, [1, 2]).Serialize());
        _repository.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var result = (await CreateHandler().Handle(new TestSourceAccountConnectionCommand(account.Id), CancellationToken.None))!;

        result.Ok.ShouldBeTrue();
        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        _telegram.Calls.ShouldBe([FakeTelegramConnection.Connect, FakeTelegramConnection.GetSelf]);
        _telegram.Requests.Single().Purpose.ShouldBe(TelegramConnectionPurpose.Test);
        _verifier.VerifiedTokens.ShouldBeEmpty();
        await _mailTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_telegram_account_cannot_start_a_microsoft_sign_in_renewal()
    {
        var account = Account(SourceKind.Telegram, SourceAuthKind.TelegramSession);
        _repository.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        var handler = new StartMicrosoftSignInCommandHandler(
            _repository,
            _tokenClient,
            new InMemoryPendingSignInStore(),
            Options.Create(new MicrosoftSignInOptions { ClientId = ConfiguredClientId }),
            new FixedClock(DateTime.UtcNow),
            NullLogger<StartMicrosoftSignInCommandHandler>.Instance);

        var outcome = await handler.Handle(new StartMicrosoftSignInCommand(null, account.Id), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.NotMicrosoftAccount);
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
    }

    private TestSourceAccountConnectionCommandHandler CreateHandler()
    {
        var resolver = CreateResolver();
        return new TestSourceAccountConnectionCommandHandler(
            _repository, resolver, _mailTester, _verifier, TelegramAccountSessions.Create(_telegram, _repository, resolver, _protector),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(),
            Substitute.For<IHackerNewsUserLookup>(), Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(),
            new SignInHaltLedger());
    }

    private MailboxCredentialResolver CreateResolver() => new(
        _repository,
        _protector,
        _tokenClient,
        new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
        Options.Create(new MicrosoftSignInOptions { ClientId = ConfiguredClientId }),
        NullLogger<MailboxCredentialResolver>.Instance);

    private static SourceAccount Account(SourceKind kind, SourceAuthKind authKind) => new()
    {
        Id = Guid.NewGuid(), Kind = kind, AuthKind = authKind, ProtectedSecret = ProtectedValue, DisplayName = "Account",
        Host = "imap.test", UserName = "someone@outlook.com", ExternalTeamId = "T0TEAM01", ExternalUserId = "U0SELF01", IsEnabled = true,
    };
}
