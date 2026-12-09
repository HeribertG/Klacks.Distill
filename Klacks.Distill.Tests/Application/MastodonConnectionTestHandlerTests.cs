// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Telegram;
using NSubstitute;
using Shouldly;
using Klacks.Distill.Api.Infrastructure.Security;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The connection test of a Mastodon account checks the stored token at the stored host and never hands the account to the mail
/// tester.
/// </summary>
[TestFixture]
public class MastodonConnectionTestHandlerTests
{
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string ProtectedValue = "protected-value";
    private const string StoredHost = "social.example";
    private const int RetryAfterSeconds = 90;

    private ISourceAccountRepository _repository = null!;
    private IMailboxCredentialResolver _credentials = null!;
    private ISourceConnectionTester _mailTester = null!;
    private FakeMastodonTokenVerifier _verifier = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public void SetUp()
    {
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, ProtectedSecret = ProtectedValue,
            Host = StoredHost, ExternalUserId = FakeMastodonTokenVerifier.DefaultIdentity.AccountId,
        };
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _credentials = Substitute.For<IMailboxCredentialResolver>();
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(Token)));
        _mailTester = Substitute.For<ISourceConnectionTester>();
        _verifier = new FakeMastodonTokenVerifier();
        _handler = new TestSourceAccountConnectionCommandHandler(
            _repository, _credentials, _mailTester, new FakeSlackTokenVerifier(),
            TelegramAccountSessions.Create(new FakeTelegram(), _repository, _credentials, Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository), _verifier, Substitute.For<IHackerNewsUserLookup>(),
            Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(),
            new SignInHaltLedger());
    }

    [TearDown]
    public async Task TearDown()
    {
        await _mailTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        _credentials.DidNotReceiveWithAnyArgs().DiscardRejectedAccessToken(default);
    }

    [Test]
    public async Task A_valid_check_of_the_same_account_is_connected_without_a_count()
    {
        var result = await Test();

        result.Ok.ShouldBeTrue();
        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        result.MessageCount.ShouldBeNull();
        _verifier.VerifiedTokens.ShouldBe([Token]);
        _verifier.Hosts.ShouldBe([StoredHost]);
        _verifier.AccountIds.ShouldBe([_account.Id]);
    }

    [Test]
    public async Task A_refused_token_marks_the_account_as_needing_sign_in_and_says_so()
    {
        _verifier.Result = MastodonTokenCheck.Refused();

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        await _repository.Received(1).MarkNeedsSignInAsync(_account.Id, ProtectedValue, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Missing_scopes_say_mastodon_missing_scope()
    {
        _verifier.Result = MastodonTokenCheck.Missing(["profile"]);

        var result = await Test();

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(SourceConnectionTestKind.MastodonMissingScope);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_rate_limit_says_mastodon_rate_limited()
    {
        _verifier.Result = MastodonTokenCheck.Limited(RetryAfterSeconds);

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.MastodonRateLimited);
    }

    [Test]
    public async Task An_identity_of_another_account_is_failed()
    {
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { AccountId = "2002" });

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_stored_account_without_an_account_id_is_failed()
    {
        _account.ExternalUserId = null;

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
    }

    [Test]
    public async Task A_writable_or_unavailable_check_is_failed()
    {
        _verifier.Result = MastodonTokenCheck.Writable(["write"]);
        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.Failed);

        _verifier.Result = MastodonTokenCheck.Unavailable();
        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
    }

    [Test]
    public async Task A_token_that_cannot_be_used_is_not_sent_to_the_instance()
    {
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired));

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        _verifier.VerifiedTokens.ShouldBeEmpty();
    }

    [TestCase(SourceKind.Mastodon, SourceAuthKind.Password)]
    [TestCase(SourceKind.Mastodon, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Imap, SourceAuthKind.MastodonToken)]
    public async Task A_row_whose_kinds_disagree_about_mastodon_reaches_neither_the_instance_nor_a_mail_server(
        SourceKind kind, SourceAuthKind authKind)
    {
        _account.Kind = kind;
        _account.AuthKind = authKind;

        var result = await Test();

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(SourceConnectionTestKind.Failed);
        _verifier.VerifiedTokens.ShouldBeEmpty();
    }

    [Test]
    public async Task A_mastodon_account_never_reaches_the_mail_tester()
    {
        await Test();

        await _mailTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }

    private async Task<SourceConnectionTestResult> Test() =>
        (await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None))!;
}
