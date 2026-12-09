// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Telegram;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The connection test of a Slack account checks the stored token at Slack and never hands the account to the mail tester; a row whose
/// kind and sign-in kind disagree about Slack is neither tested at Slack, nor at a mail server, nor refreshed at Microsoft.
/// </summary>
[TestFixture]
public class SlackConnectionTestHandlerTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string ProtectedValue = "protected-value";
    private const string ConfiguredClientId = "11111111-2222-3333-4444-555555555555";

    private ISourceAccountRepository _repository = null!;
    private IMailboxCredentialResolver _credentials = null!;
    private ISourceConnectionTester _mailTester = null!;
    private FakeSlackTokenVerifier _verifier = null!;
    private FakeTelegram _telegram = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public void SetUp()
    {
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, ProtectedSecret = ProtectedValue,
            Host = "example.slack.com", ExternalTeamId = FakeSlackTokenVerifier.DefaultIdentity.TeamId,
            ExternalUserId = FakeSlackTokenVerifier.DefaultIdentity.UserId,
        };
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _credentials = Substitute.For<IMailboxCredentialResolver>();
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(Token)));
        _mailTester = Substitute.For<ISourceConnectionTester>();
        _verifier = new FakeSlackTokenVerifier();
        _telegram = new FakeTelegram();
        _handler = new TestSourceAccountConnectionCommandHandler(
            _repository, _credentials, _mailTester, _verifier,
            TelegramAccountSessions.Create(_telegram, _repository, _credentials, Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(),
            Substitute.For<IHackerNewsUserLookup>(), Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(),
            new SignInHaltLedger());
    }

    [TearDown]
    public async Task TearDown()
    {
        await _mailTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        _credentials.DidNotReceiveWithAnyArgs().DiscardRejectedAccessToken(default);
    }

    [Test]
    public async Task A_working_token_of_the_stored_workspace_and_user_is_connected_without_a_message_count()
    {
        var result = await Test();

        result.Ok.ShouldBeTrue();
        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        result.MessageCount.ShouldBeNull();
        _verifier.VerifiedTokens.ShouldBe([Token]);
        _verifier.AccountIds.ShouldBe([_account.Id]);
    }

    [Test]
    public async Task A_refused_token_marks_the_account_as_needing_a_new_token()
    {
        _verifier.Result = SlackTokenCheck.Refused();

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        await _repository.Received(1).MarkNeedsSignInAsync(_account.Id, ProtectedValue, Arg.Any<CancellationToken>());
    }

    private static IEnumerable<TestCaseData> OtherOutcomes()
    {
        yield return new TestCaseData(SlackTokenCheck.Missing(["search:read"]), SourceConnectionTestKind.SlackMissingScope);
        yield return new TestCaseData(SlackTokenCheck.Limited(90), SourceConnectionTestKind.SlackRateLimited);
        yield return new TestCaseData(SlackTokenCheck.Unavailable(), SourceConnectionTestKind.Failed);
        yield return new TestCaseData(
            SlackTokenCheck.Valid(FakeSlackTokenVerifier.DefaultIdentity with { TeamId = "T0OTHER1" }), SourceConnectionTestKind.Failed);
        yield return new TestCaseData(
            SlackTokenCheck.Valid(FakeSlackTokenVerifier.DefaultIdentity with { UserId = "U0OTHER1" }), SourceConnectionTestKind.Failed);
    }

    [TestCaseSource(nameof(OtherOutcomes))]
    public async Task Every_other_check_result_has_its_kind_and_is_not_ok(SlackTokenCheck check, SourceConnectionTestKind expected)
    {
        _verifier.Result = check;

        var result = await Test();

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(expected);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_token_that_cannot_be_used_is_not_sent_to_slack()
    {
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired));

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        _verifier.VerifiedTokens.ShouldBeEmpty();
    }

    [TestCase(SourceKind.Slack, SourceAuthKind.MicrosoftOAuth)]
    [TestCase(SourceKind.Slack, SourceAuthKind.Password)]
    [TestCase(SourceKind.Imap, SourceAuthKind.SlackUserToken)]
    public async Task A_row_whose_kinds_disagree_about_slack_reaches_neither_slack_nor_a_mail_server_nor_microsoft(
        SourceKind kind, SourceAuthKind authKind)
    {
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _account.Kind = kind;
        _account.AuthKind = authKind;
        _account.ProtectedSecret = protector.Protect(Token);
        var resolver = new MailboxCredentialResolver(
            _repository,
            protector,
            tokenClient,
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions { ClientId = ConfiguredClientId }),
            NullLogger<MailboxCredentialResolver>.Instance);
        var handler = new TestSourceAccountConnectionCommandHandler(
            _repository, resolver, _mailTester, _verifier, TelegramAccountSessions.Create(_telegram, _repository, resolver, protector),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(),
            Substitute.For<IHackerNewsUserLookup>(), Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(),
            new SignInHaltLedger());

        var result = (await handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None))!;

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(SourceConnectionTestKind.Failed);
        _verifier.VerifiedTokens.ShouldBeEmpty();
        _telegram.Requests.ShouldBeEmpty();
        await tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    private async Task<SourceConnectionTestResult> Test() =>
        (await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None))!;
}
