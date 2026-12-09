// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Telegram;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The connection test of a Hacker News account asks the API for the stored user name and never reaches the mail tester or the
/// credential resolver.
/// </summary>
[TestFixture]
public class HackerNewsConnectionTestHandlerTests
{
    private ISourceAccountRepository _repository = null!;
    private IMailboxCredentialResolver _credentials = null!;
    private ISourceConnectionTester _mailTester = null!;
    private FakeHackerNewsUserLookup _lookup = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public void SetUp()
    {
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile, ProtectedSecret = string.Empty,
            Host = string.Empty, UserName = "owner", ExternalUserId = "owner",
        };
        _repository = Substitute.For<ISourceAccountRepository>();
        _repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _credentials = Substitute.For<IMailboxCredentialResolver>();
        _mailTester = Substitute.For<ISourceConnectionTester>();
        _lookup = new FakeHackerNewsUserLookup();
        _handler = new TestSourceAccountConnectionCommandHandler(
            _repository, _credentials, _mailTester, new FakeSlackTokenVerifier(),
            TelegramAccountSessions.Create(new FakeTelegram(), _repository, _credentials, Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(), _lookup,
            Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(),
            new SignInHaltLedger());
    }

    [Test]
    public async Task A_found_user_is_connected_without_a_count()
    {
        var result = await TestAsync();

        result.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        result.Ok.ShouldBeTrue();
        result.MessageCount.ShouldBeNull();
        _lookup.CheckedNames.ShouldBe(["owner"]);
    }

    [Test]
    public async Task An_unknown_user_is_hacker_news_user_not_found()
    {
        _lookup.Result = HackerNewsUserCheckKind.NotFound;

        (await TestAsync()).Kind.ShouldBe(SourceConnectionTestKind.HackerNewsUserNotFound);
    }

    [Test]
    public async Task A_failure_is_failed()
    {
        _lookup.Result = HackerNewsUserCheckKind.Unavailable;

        (await TestAsync()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
    }

    [Test]
    public async Task A_hacker_news_account_never_reaches_the_mail_tester_or_the_resolver()
    {
        await TestAsync();

        await _mailTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        await _credentials.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
        await _repository.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_kind_7_row_with_another_auth_kind_is_failed_without_a_lookup()
    {
        _account.AuthKind = SourceAuthKind.Password;

        (await TestAsync()).Kind.ShouldBe(SourceConnectionTestKind.Failed);
        _lookup.CheckedNames.ShouldBeEmpty();
    }

    private async Task<Klacks.Distill.Api.Application.Resources.SourceConnectionTestResult> TestAsync() =>
        (await _handler.Handle(new TestSourceAccountConnectionCommand(_account.Id), CancellationToken.None))!;
}
