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
/// The connection test of a Discourse account asks the forum who the stored key belongs to and never reaches the mail tester.
/// </summary>
[TestFixture]
public class DiscourseConnectionTestHandlerTests
{
    private const string Key = "0123456789abcdef0123456789abcdef";
    private const string ProtectedValue = "protected-value";
    private const string StoredHost = "forum.example";
    private const int RetryAfterSeconds = 90;

    private ISourceAccountRepository _repository = null!;
    private IMailboxCredentialResolver _credentials = null!;
    private ISourceConnectionTester _mailTester = null!;
    private FakeDiscourseIdentityLookup _lookup = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public void SetUp()
    {
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, ProtectedSecret = ProtectedValue,
            Host = StoredHost, ExternalUserId = FakeDiscourseIdentityLookup.DefaultIdentity.UserId,
        };
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _credentials = Substitute.For<IMailboxCredentialResolver>();
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(Key)));
        _mailTester = Substitute.For<ISourceConnectionTester>();
        _lookup = new FakeDiscourseIdentityLookup();
        _handler = new TestSourceAccountConnectionCommandHandler(
            _repository, _credentials, _mailTester, new FakeSlackTokenVerifier(),
            TelegramAccountSessions.Create(new FakeTelegram(), _repository, _credentials, Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(),
            Substitute.For<IHackerNewsUserLookup>(), _lookup, Substitute.For<IMisskeyTokenProbe>(),
            new SignInHaltLedger());
    }

    [Test]
    public async Task The_same_user_is_connected_without_a_count()
    {
        var result = await Test();

        result.Ok.ShouldBeTrue();
        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        result.MessageCount.ShouldBeNull();
        _lookup.Checks.ShouldBe([(_account.Id, StoredHost, Key)]);
    }

    [Test]
    public async Task A_refused_key_marks_needs_sign_in()
    {
        _lookup.Result = new DiscourseIdentityCheck(DiscourseIdentityCheckKind.KeyRefused);

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        await _repository.Received(1).MarkNeedsSignInAsync(_account.Id, ProtectedValue, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Another_user_is_failed()
    {
        _lookup.Result = new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Found, new DiscourseIdentity("99", "other"));

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_rate_limit_is_discourse_rate_limited()
    {
        _lookup.Result = new DiscourseIdentityCheck(DiscourseIdentityCheckKind.RateLimited, RetryAfterSeconds: RetryAfterSeconds);

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.DiscourseRateLimited);
    }

    [Test]
    public async Task An_unavailable_forum_is_failed()
    {
        _lookup.Result = new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Unavailable);

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
    }

    [Test]
    public async Task An_undecryptable_secret_needs_sign_in_and_asks_no_forum()
    {
        _credentials.ResolveAsync(_account, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired));

        (await Test()).Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        _lookup.Checks.ShouldBeEmpty();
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
