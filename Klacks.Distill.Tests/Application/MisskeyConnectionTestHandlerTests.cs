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

/// <summary>
/// The connection test of a Misskey account probes the stored token at the stored host (the notification list, then the chat history)
/// and never reaches the mail tester.
/// </summary>
[TestFixture]
public class MisskeyConnectionTestHandlerTests
{
    private const string Token = "abcdefghij0123456789ABCDEFGHIJ01";
    private const string ProtectedValue = "protected-value";
    private const string StoredHost = "misskey.example";
    private const int RetryAfterSeconds = 90;

    private ISourceAccountRepository _repository = null!;
    private IMailboxCredentialResolver _credentials = null!;
    private ISourceConnectionTester _mailTester = null!;
    private FakeMisskeyTokenProbe _probe = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public void SetUp()
    {
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, ProtectedSecret = ProtectedValue,
            Host = StoredHost, ExternalUserId = "9z0aaaaaaa",
        };
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _credentials = Substitute.For<IMailboxCredentialResolver>();
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(Token)));
        _mailTester = Substitute.For<ISourceConnectionTester>();
        _probe = new FakeMisskeyTokenProbe();
        _handler = new TestSourceAccountConnectionCommandHandler(
            _repository, _credentials, _mailTester, new FakeSlackTokenVerifier(),
            TelegramAccountSessions.Create(new FakeTelegram(), _repository, _credentials, Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(),
            Substitute.For<IHackerNewsUserLookup>(), Substitute.For<IDiscourseIdentityLookup>(), _probe,
            new SignInHaltLedger());
    }

    [Test]
    public async Task Working_notifications_and_chat_are_connected()
    {
        var result = await Test();

        result.Ok.ShouldBeTrue();
        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        result.MessageCount.ShouldBeNull();
        _probe.Probes.ShouldBe([(_account.Id, StoredHost, Token)]);
        _probe.ChatProbes.ShouldBe([(_account.Id, StoredHost, Token)]);
    }

    [Test]
    public async Task Working_notifications_without_chat_is_chat_unavailable()
    {
        _probe.ChatWorks = false;

        var result = await Test();

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(SourceConnectionTestKind.MisskeyChatUnavailable);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_refused_token_marks_needs_sign_in_and_asks_no_chat()
    {
        _probe.Probe = new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.Refused);

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        await _repository.Received(1).MarkNeedsSignInAsync(_account.Id, ProtectedValue, Arg.Any<CancellationToken>());
        _probe.ChatProbes.ShouldBeEmpty();
    }

    [Test]
    public async Task A_token_without_the_permission_is_failed_and_not_a_sign_in()
    {
        _probe.Probe = new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.MissingPermission);

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_rate_limit_is_misskey_rate_limited()
    {
        _probe.Probe = new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.RateLimited, RetryAfterSeconds);

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.MisskeyRateLimited);
        _probe.ChatProbes.ShouldBeEmpty();
    }

    [Test]
    public async Task An_unavailable_server_is_failed()
    {
        _probe.Probe = new MisskeyTokenProbeAnswer(MisskeyTokenProbeResult.Unavailable);

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
    }

    [Test]
    public async Task An_undecryptable_secret_needs_sign_in_and_asks_no_server()
    {
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired));

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        _probe.Probes.ShouldBeEmpty();
    }

    [Test]
    public async Task It_never_reaches_the_mail_tester()
    {
        await Test();

        await _mailTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        _credentials.DidNotReceiveWithAnyArgs().DiscardRejectedAccessToken(default);
    }

    private async Task<SourceConnectionTestResult> Test() =>
        (await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None))!;
}
