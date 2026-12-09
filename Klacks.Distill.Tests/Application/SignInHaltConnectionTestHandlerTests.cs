// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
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
/// The sign-in halt in the connection test: the third rejected password of a mailbox answers the halt, every further test answers
/// it without contacting the provider until the owner released one try, a green test forgets the count, only a rejected sign-in
/// counts, a Microsoft mailbox is never halted, and the count belongs to the mailbox (user name and host), not to the account row.
/// </summary>
[TestFixture]
public class SignInHaltConnectionTestHandlerTests
{
    private const string UserName = "anna@example.org";
    private const string Host = "imap.example.org";
    private const int MessageCount = 1;

    private ISourceAccountRepository _repository = null!;
    private IMailboxCredentialResolver _credentials = null!;
    private ISourceConnectionTester _tester = null!;
    private SignInHaltLedger _halts = null!;
    private TestSourceAccountConnectionCommandHandler _handler = null!;
    private SourceAccount _passwordMailbox = null!;
    private SourceAccount _microsoftMailbox = null!;
    private Func<SourceConnectionTestResult> _answer = null!;

    [SetUp]
    public void SetUp()
    {
        _passwordMailbox = Mailbox(SourceAuthKind.Password);
        _microsoftMailbox = Mailbox(SourceAuthKind.MicrosoftOAuth);
        _repository = Substitute.For<ISourceAccountRepository>();
        _credentials = Substitute.For<IMailboxCredentialResolver>();
        _credentials.ResolveAsync(Arg.Is<SourceAccount>(account => account.AuthKind == SourceAuthKind.Password), Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.Password("a-wrong-password")));
        _credentials.ResolveAsync(Arg.Is<SourceAccount>(account => account.AuthKind == SourceAuthKind.MicrosoftOAuth), Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken("an-access-token")));
        _tester = Substitute.For<ISourceConnectionTester>();
        _answer = () => SourceConnectionTestResult.Connected(MessageCount);
        _tester.TestAsync(default!, default!, default).ReturnsForAnyArgs(_ => _answer());
        _halts = new SignInHaltLedger();
        _handler = new TestSourceAccountConnectionCommandHandler(
            _repository, _credentials, _tester, new FakeSlackTokenVerifier(),
            TelegramAccountSessions.Create(new FakeTelegram(), _repository, _credentials, Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository), Substitute.For<IMastodonTokenVerifier>(),
            Substitute.For<IHackerNewsUserLookup>(), Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(),
            _halts);
    }

    private static SourceAccount Mailbox(SourceAuthKind authKind) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, UserName = UserName, Host = Host, Folder = "INBOX",
        ProtectedSecret = "protected-value",
    };

    private void TesterAnswers(SourceConnectionTestKind kind) => _answer = () => SourceConnectionTestResult.Failure(kind);

    private void TesterConnects() => _answer = () => SourceConnectionTestResult.Connected(MessageCount);

    private async Task<SourceConnectionTestResult> TestAsync(SourceAccount account)
    {
        _repository.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        return (await _handler.Handle(new TestSourceAccountConnectionCommand(account.Id), CancellationToken.None))!;
    }

    [Test]
    public async Task The_third_rejected_password_halts_and_the_next_test_does_not_contact_the_provider()
    {
        TesterAnswers(SourceConnectionTestKind.AuthenticationFailed);

        (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.SignInHalted);

        _tester.ClearReceivedCalls();
        _credentials.ClearReceivedCalls();
        var halted = await TestAsync(_passwordMailbox);

        halted.Kind.ShouldBe(SourceConnectionTestKind.SignInHalted);
        halted.Ok.ShouldBeFalse();
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        await _credentials.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
    }

    [Test]
    public async Task After_a_release_exactly_one_test_reaches_the_provider()
    {
        TesterAnswers(SourceConnectionTestKind.AuthenticationFailed);
        for (var attempt = 0; attempt < SignInHaltDefaults.RejectionLimit; attempt++)
        {
            await TestAsync(_passwordMailbox);
        }

        _halts.Release(SignInHaltLedger.KeyOf(UserName, Host)).ShouldBeTrue();
        _tester.ClearReceivedCalls();

        (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.SignInHalted);
        await _tester.ReceivedWithAnyArgs(1).TestAsync(default!, default!, default);
    }

    [Test]
    public async Task A_green_test_after_the_release_ends_the_halt()
    {
        TesterAnswers(SourceConnectionTestKind.AuthenticationFailed);
        for (var attempt = 0; attempt < SignInHaltDefaults.RejectionLimit; attempt++)
        {
            await TestAsync(_passwordMailbox);
        }

        _halts.Release(SignInHaltLedger.KeyOf(UserName, Host));
        TesterConnects();

        (await TestAsync(_passwordMailbox)).Ok.ShouldBeTrue();
        (await TestAsync(_passwordMailbox)).Ok.ShouldBeTrue();
    }

    [Test]
    public async Task A_green_test_forgets_the_rejections()
    {
        TesterAnswers(SourceConnectionTestKind.AuthenticationFailed);
        await TestAsync(_passwordMailbox);
        await TestAsync(_passwordMailbox);
        TesterConnects();
        (await TestAsync(_passwordMailbox)).Ok.ShouldBeTrue();

        TesterAnswers(SourceConnectionTestKind.AuthenticationFailed);
        (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
    }

    [TestCase(SourceConnectionTestKind.ServerUnreachable)]
    [TestCase(SourceConnectionTestKind.TlsFailed)]
    [TestCase(SourceConnectionTestKind.Failed)]
    public async Task Only_a_rejected_sign_in_counts(SourceConnectionTestKind other)
    {
        TesterAnswers(other);

        for (var attempt = 0; attempt < SignInHaltDefaults.RejectionLimit + 2; attempt++)
        {
            (await TestAsync(_passwordMailbox)).Kind.ShouldBe(other);
        }
    }

    [Test]
    public async Task A_password_that_cannot_be_read_counts_nothing()
    {
        _credentials.ResolveAsync(_passwordMailbox, Arg.Any<CancellationToken>())
            .Returns(MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.Unreadable));

        for (var attempt = 0; attempt < SignInHaltDefaults.RejectionLimit + 2; attempt++)
        {
            (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.Failed);
        }
    }

    [Test]
    public async Task A_microsoft_mailbox_is_never_halted()
    {
        TesterAnswers(SourceConnectionTestKind.AuthenticationFailed);

        for (var attempt = 0; attempt < SignInHaltDefaults.RejectionLimit + 2; attempt++)
        {
            (await TestAsync(_microsoftMailbox)).Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        }
    }

    [Test]
    public async Task Deleting_and_adding_the_mailbox_again_does_not_reset_the_count()
    {
        TesterAnswers(SourceConnectionTestKind.AuthenticationFailed);
        await TestAsync(_passwordMailbox);
        await TestAsync(_passwordMailbox);

        var again = Mailbox(SourceAuthKind.Password);

        (await TestAsync(again)).Kind.ShouldBe(SourceConnectionTestKind.SignInHalted);
    }

    [Test]
    public async Task A_test_that_ends_without_an_answer_of_the_provider_counts_nothing()
    {
        _answer = () => throw new TimeoutException();
        for (var attempt = 0; attempt < SignInHaltDefaults.RejectionLimit + 1; attempt++)
        {
            await Should.ThrowAsync<TimeoutException>(() => TestAsync(_passwordMailbox));
        }

        TesterAnswers(SourceConnectionTestKind.AuthenticationFailed);

        (await TestAsync(_passwordMailbox)).Kind.ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
    }
}
