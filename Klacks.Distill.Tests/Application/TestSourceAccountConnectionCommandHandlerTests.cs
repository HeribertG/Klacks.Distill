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

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class TestSourceAccountConnectionCommandHandlerTests
{
    private const string Secret = "mailbox-secret-5d41402a";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string SecondAccessToken = "second-access-marker-7d6e";
    private const int MessageCount = 42;

    private ISourceAccountRepository _repository = null!;
    private IMailboxCredentialResolver _credentials = null!;
    private ISourceConnectionTester _tester = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _account = null!;
    private MailboxCredential _credential = null!;

    [SetUp]
    public void SetUp()
    {
        _account = new SourceAccount { Id = Guid.NewGuid(), ProtectedSecret = "protected-value", Folder = "INBOX" };
        _credential = MailboxCredential.Password(Secret);
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _credentials = Substitute.For<IMailboxCredentialResolver>();
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>()).Returns(MailboxCredentialResolution.Resolved(_credential));
        _tester = Substitute.For<ISourceConnectionTester>();
        _handler = new TestSourceAccountConnectionCommandHandler(
            _repository, _credentials, _tester, new FakeSlackTokenVerifier(),
            TelegramAccountSessions.Create(new FakeTelegram(), _repository, _credentials, Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(),
            Substitute.For<IHackerNewsUserLookup>(), Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(),
            new SignInHaltLedger());
    }

    [Test]
    public async Task An_unknown_account_gives_null_and_nothing_is_resolved_or_tested()
    {
        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(Guid.NewGuid()), CancellationToken.None);

        result.ShouldBeNull();
        await _credentials.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }

    [Test]
    public async Task The_resolved_credential_is_handed_to_the_tester_and_its_result_is_returned_unchanged()
    {
        var expected = SourceConnectionTestResult.Connected(MessageCount);
        _tester.TestAsync(_account, _credential, Arg.Any<CancellationToken>()).Returns(expected);

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result.ShouldBe(expected);
        result!.Ok.ShouldBeTrue();
        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        result.MessageCount.ShouldBe(MessageCount);
    }

    [TestCase(SourceConnectionTestKind.AuthenticationFailed)]
    [TestCase(SourceConnectionTestKind.ServerUnreachable)]
    [TestCase(SourceConnectionTestKind.TlsFailed)]
    [TestCase(SourceConnectionTestKind.FolderNotFound)]
    [TestCase(SourceConnectionTestKind.Failed)]
    public async Task A_failed_connection_is_not_ok_and_has_no_message_count(SourceConnectionTestKind kind)
    {
        _tester.TestAsync(_account, _credential, Arg.Any<CancellationToken>()).Returns(SourceConnectionTestResult.Failure(kind));

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result!.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(kind);
        result.MessageCount.ShouldBeNull();
    }

    [Test]
    public async Task A_rejected_password_is_not_tried_again()
    {
        _tester.TestAsync(_account, _credential, Arg.Any<CancellationToken>())
            .Returns(SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result!.Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        await _tester.ReceivedWithAnyArgs(1).TestAsync(default!, default!, default);
        _credentials.DidNotReceiveWithAnyArgs().DiscardRejectedAccessToken(default);
    }

    [Test]
    public async Task A_rejected_access_token_is_replaced_once_and_the_second_test_is_returned()
    {
        var rejected = MailboxCredential.AccessToken(AccessToken);
        var renewed = MailboxCredential.AccessToken(SecondAccessToken);
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(rejected), MailboxCredentialResolution.Resolved(renewed));
        _tester.TestAsync(_account, rejected, Arg.Any<CancellationToken>())
            .Returns(SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));
        _tester.TestAsync(_account, renewed, Arg.Any<CancellationToken>()).Returns(SourceConnectionTestResult.Connected(MessageCount));

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result.ShouldBe(SourceConnectionTestResult.Connected(MessageCount));
        _credentials.Received(1).DiscardRejectedAccessToken(_account.Id);
        await _credentials.Received(2).ResolveAsync(_account, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task An_access_token_rejected_twice_is_reported_after_exactly_one_retry()
    {
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(AccessToken)));
        _tester.TestAsync(_account, Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>())
            .Returns(SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result!.Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        await _tester.ReceivedWithAnyArgs(2).TestAsync(default!, default!, default);
        _credentials.Received(2).DiscardRejectedAccessToken(_account.Id);
    }

    [Test]
    public async Task When_the_retry_cannot_get_a_new_access_token_its_own_kind_is_reported()
    {
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>()).Returns(
            MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(AccessToken)),
            MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired));
        _tester.TestAsync(_account, Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>())
            .Returns(SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result.ShouldBe(SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired));
        await _tester.ReceivedWithAnyArgs(1).TestAsync(default!, default!, default);
    }

    [TestCase(MailboxCredentialStatus.Unreadable, SourceConnectionTestKind.Failed)]
    [TestCase(MailboxCredentialStatus.SignInRequired, SourceConnectionTestKind.SignInRequired)]
    [TestCase(MailboxCredentialStatus.SignInNotConfigured, SourceConnectionTestKind.SignInNotConfigured)]
    [TestCase(MailboxCredentialStatus.SignInServiceUnreachable, SourceConnectionTestKind.SignInServiceUnreachable)]
    [TestCase(MailboxCredentialStatus.SignInAppRejected, SourceConnectionTestKind.SignInAppRejected)]
    public async Task A_credential_that_cannot_be_resolved_gives_its_own_kind_and_no_mailbox_is_contacted(
        MailboxCredentialStatus status, SourceConnectionTestKind expected)
    {
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>()).Returns(MailboxCredentialResolution.Unresolved(status));

        var result = await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None);

        result.ShouldBe(SourceConnectionTestResult.Failure(expected));
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }
}
