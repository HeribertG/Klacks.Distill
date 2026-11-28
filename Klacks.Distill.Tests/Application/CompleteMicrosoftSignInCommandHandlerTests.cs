// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class CompleteMicrosoftSignInCommandHandlerTests
{
    private const string DeviceCode = "device-code-marker-9a1b";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string RefreshToken = "refresh-token-marker-4e5f";
    private const string DisplayName = "Outlook";
    private const string MailboxAddress = "someone@outlook.com";
    private const int IntervalSeconds = 5;
    private const int LifetimeSeconds = 900;
    private const int SlowDownStepSeconds = 5;
    private const int TokenLifetimeSeconds = 3600;
    private const int MessageCount = 3;
    private const int TestTimeoutSeconds = 10;
    private const int DatabaseLatencyMilliseconds = 100;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private ISourceAccountRepository _repository = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private ISourceConnectionTester _tester = null!;
    private InMemoryPendingSignInStore _store = null!;
    private DataProtectionSecretProtector _protector = null!;
    private InMemoryMicrosoftAccessTokenCache _tokenCache = null!;
    private IDistillClock _clock = null!;
    private LogCapture _logs = null!;
    private IOpenLinkConsentCompleter _openLinkConsent = null!;
    private InMemoryMicrosoftGraphTokenCache _graphTokens = null!;
    private CompleteMicrosoftSignInCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ISourceAccountRepository>();
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _tester = Substitute.For<ISourceConnectionTester>();
        _tester.TestAsync(Arg.Any<SourceAccount>(), Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>())
            .Returns(SourceConnectionTestResult.Connected(MessageCount));
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _store = new InMemoryPendingSignInStore();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _tokenCache = new InMemoryMicrosoftAccessTokenCache(new AdjustableTimeProvider(new DateTimeOffset(Now)));
        _clock = Substitute.For<IDistillClock>();
        _clock.UtcNow.Returns(Now.AddSeconds(IntervalSeconds));
        _logs = new LogCapture();
        _openLinkConsent = Substitute.For<IOpenLinkConsentCompleter>();
        _graphTokens = new InMemoryMicrosoftGraphTokenCache(new AdjustableTimeProvider(new DateTimeOffset(Now)));
        _handler = new CompleteMicrosoftSignInCommandHandler(
            _repository, _tokenClient, _store, _protector, _tokenCache, _tester, new MailboxCreationLock(), _clock,
            new CapturingLogger<CompleteMicrosoftSignInCommandHandler>(_logs), _graphTokens, _openLinkConsent);
    }

    [Test]
    public async Task An_unknown_sign_in_is_reported_and_microsoft_is_not_asked()
    {
        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(Guid.NewGuid()), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.UnknownSignIn);
        await _tokenClient.DidNotReceiveWithAnyArgs().PollDeviceCodeAsync(default!, default);
    }

    [Test]
    public async Task A_poll_before_the_interval_is_pending_without_asking_microsoft()
    {
        var signIn = Hold(null);
        _clock.UtcNow.Returns(Now);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Pending);
        await _tokenClient.DidNotReceiveWithAnyArgs().PollDeviceCodeAsync(default!, default);
    }

    [Test]
    public async Task A_pending_answer_keeps_the_sign_in_and_the_next_poll_waits_one_interval()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Pending));

        var first = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);
        var second = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        first.Result.ShouldBe(CompleteMicrosoftSignInResult.Pending);
        second.Result.ShouldBe(CompleteMicrosoftSignInResult.Pending);
        await _tokenClient.Received(1).PollDeviceCodeAsync(DeviceCode, Arg.Any<CancellationToken>());
        _store.Find(signIn.Id).ShouldNotBeNull();
    }

    [Test]
    public async Task Slow_down_is_pending_and_lengthens_the_interval()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.SlowDown));

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Pending);
        signIn.IntervalSeconds.ShouldBe(IntervalSeconds + SlowDownStepSeconds);
        _store.Find(signIn.Id).ShouldNotBeNull();
    }

    [Test]
    public async Task After_slow_down_the_next_poll_waits_the_longer_interval()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.SlowDown));
        await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        _clock.UtcNow.Returns(Now.AddSeconds(IntervalSeconds + IntervalSeconds));
        await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);
        await _tokenClient.Received(1).PollDeviceCodeAsync(DeviceCode, Arg.Any<CancellationToken>());

        _clock.UtcNow.Returns(Now.AddSeconds(IntervalSeconds + SlowDownStepSeconds + IntervalSeconds));
        await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);
        await _tokenClient.Received(2).PollDeviceCodeAsync(DeviceCode, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_poll_without_a_usable_answer_keeps_the_sign_in_and_asks_again_after_the_interval()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Unavailable));

        var first = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);
        _clock.UtcNow.Returns(Now.AddSeconds(IntervalSeconds * 2));
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        var second = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        first.Result.ShouldBe(CompleteMicrosoftSignInResult.Pending);
        _store.Find(signIn.Id).ShouldBeNull();
        second.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        await _tokenClient.Received(2).PollDeviceCodeAsync(DeviceCode, Arg.Any<CancellationToken>());
        LogShowsNoSecret();
    }

    [TestCase(MicrosoftTokenPollKind.Declined, CompleteMicrosoftSignInResult.Declined)]
    [TestCase(MicrosoftTokenPollKind.Expired, CompleteMicrosoftSignInResult.Expired)]
    [TestCase(MicrosoftTokenPollKind.Failed, CompleteMicrosoftSignInResult.Failed)]
    [TestCase(MicrosoftTokenPollKind.ClientRejected, CompleteMicrosoftSignInResult.ClientRejected)]
    public async Task Each_final_answer_ends_the_sign_in_without_storing_anything(
        MicrosoftTokenPollKind answer, CompleteMicrosoftSignInResult expected)
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Of(answer));

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(expected);
        outcome.AccountId.ShouldBeNull();
        _store.Find(signIn.Id).ShouldBeNull();
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_code_past_its_expiry_is_expired_without_asking_microsoft()
    {
        var signIn = Hold(null);
        _clock.UtcNow.Returns(Now.AddSeconds(LifetimeSeconds));

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Expired);
        _store.Find(signIn.Id).ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().PollDeviceCodeAsync(default!, default);
    }

    [Test]
    public async Task A_successful_sign_in_creates_a_microsoft_account_pinned_to_the_microsoft_mail_server_with_the_encrypted_refresh_token()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        SourceAccount? stored = null;
        await _repository.AddAsync(Arg.Do<SourceAccount>(account => stored = account), Arg.Any<CancellationToken>());

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        stored.ShouldNotBeNull();
        outcome.AccountId.ShouldBe(stored.Id);
        stored.Kind.ShouldBe(SourceKind.Imap);
        stored.AuthKind.ShouldBe(SourceAuthKind.MicrosoftOAuth);
        stored.DisplayName.ShouldBe(DisplayName);
        stored.Host.ShouldBe(MicrosoftMailboxDefaults.ImapHost);
        stored.Host.ShouldBe("outlook.office365.com");
        stored.Port.ShouldBe(MicrosoftMailboxDefaults.ImapPort);
        stored.Port.ShouldBe(993);
        stored.UseSsl.ShouldBeTrue();
        stored.UserName.ShouldBe(MailboxAddress);
        stored.Folder.ShouldBe(MicrosoftMailboxDefaults.Folder);
        stored.IsEnabled.ShouldBeTrue();
        stored.NeedsSignIn.ShouldBeFalse();
        stored.CreatedUtc.ShouldBe(Now.AddSeconds(IntervalSeconds));
        stored.ProtectedSecret.ShouldNotContain(RefreshToken);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(RefreshToken);
        _store.Find(signIn.Id).ShouldBeNull();
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_success_without_a_refresh_token_is_a_failure_and_nothing_is_stored()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, null)));

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Failed);
        _store.Find(signIn.Id).ShouldBeNull();
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _repository.DidNotReceiveWithAnyArgs().SaveRenewedSignInAsync(default, default!, default, default);
    }

    [Test]
    public async Task A_renewed_sign_in_stores_the_token_for_the_same_account_and_drops_its_cached_access_token()
    {
        var accountId = Guid.NewGuid();
        var signIn = Hold(accountId);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        _repository.SaveRenewedSignInAsync(accountId, Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(true);
        _tokenCache.Store(accountId, "old-chain-access-token", TokenLifetimeSeconds);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        outcome.AccountId.ShouldBe(accountId);
        await _repository.Received(1).SaveRenewedSignInAsync(
            accountId, Arg.Is<string>(value => _protector.Unprotect(value) == RefreshToken), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        _tokenCache.TryGet(accountId).ShouldBeNull();
        _tokenCache.LockCount.ShouldBe(0);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_renewal_for_an_account_deleted_meanwhile_is_unknown_account_and_frees_the_lock()
    {
        var signIn = Hold(Guid.NewGuid());
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        _repository.SaveRenewedSignInAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(false);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.UnknownAccount);
        outcome.AccountId.ShouldBeNull();
        _tokenCache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task A_sign_in_that_succeeded_is_stored_even_if_the_caller_cancels_afterwards()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        CancellationToken? storeToken = null;
        await _repository.AddAsync(Arg.Any<SourceAccount>(), Arg.Do<CancellationToken>(token => storeToken = token));

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), cancelled.Token);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        storeToken!.Value.CanBeCanceled.ShouldBeFalse();
        _tester.ReceivedCalls().Single().GetArguments().OfType<CancellationToken>().Single().CanBeCanceled.ShouldBeFalse();
    }

    [Test]
    public async Task A_caller_that_cancels_while_microsoft_answers_with_the_tokens_does_not_lose_the_sign_in()
    {
        var signIn = Hold(null);
        using var caller = new CancellationTokenSource();
        _tokenClient.PollDeviceCodeAsync(DeviceCode, Arg.Any<CancellationToken>()).Returns(async call =>
        {
            var token = call.Arg<CancellationToken>();
            await caller.CancelAsync();
            token.ThrowIfCancellationRequested();
            await Task.Yield();
            return MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken));
        });

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), caller.Token);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        await _repository.Received(1).AddAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>());
        _store.Find(signIn.Id).ShouldBeNull();
    }

    [Test]
    public async Task The_new_access_token_is_tried_on_the_pinned_microsoft_mail_server_with_the_mailbox_address()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        SourceAccount? probe = null;
        MailboxCredential? credential = null;
        _tester.TestAsync(
                Arg.Do<SourceAccount>(account => probe = account), Arg.Do<MailboxCredential>(value => credential = value), Arg.Any<CancellationToken>())
            .Returns(SourceConnectionTestResult.Connected(MessageCount));

        await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        probe.ShouldNotBeNull();
        probe.Host.ShouldBe(MicrosoftMailboxDefaults.ImapHost);
        probe.Port.ShouldBe(MicrosoftMailboxDefaults.ImapPort);
        probe.UseSsl.ShouldBeTrue();
        probe.Folder.ShouldBe(MicrosoftMailboxDefaults.Folder);
        probe.UserName.ShouldBe(MailboxAddress);
        credential.ShouldNotBeNull();
        credential.IsAccessToken.ShouldBeTrue();
        credential.Secret.ShouldBe(AccessToken);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_new_account_the_mail_server_refuses_is_not_created_and_the_sign_in_ends()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        MailServerAnswers(SourceConnectionTestKind.AuthenticationFailed);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.MailboxRefusedLogin);
        outcome.AccountId.ShouldBeNull();
        _store.Find(signIn.Id).ShouldBeNull();
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_renewal_the_mail_server_refuses_keeps_the_stored_sign_in_and_the_cached_access_token()
    {
        var accountId = Guid.NewGuid();
        var signIn = Hold(accountId);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        MailServerAnswers(SourceConnectionTestKind.AuthenticationFailed);
        _tokenCache.Store(accountId, "old-chain-access-token", TokenLifetimeSeconds);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.MailboxRefusedLogin);
        outcome.AccountId.ShouldBeNull();
        _store.Find(signIn.Id).ShouldBeNull();
        await _repository.DidNotReceiveWithAnyArgs().SaveRenewedSignInAsync(default, default!, default, default);
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        _tokenCache.TryGet(accountId).ShouldBe("old-chain-access-token");
        _tokenCache.LockCount.ShouldBe(0);
        LogShowsNoSecret();
    }

    [TestCase(SourceConnectionTestKind.Connected, true)]
    [TestCase(SourceConnectionTestKind.FolderNotFound, true)]
    [TestCase(SourceConnectionTestKind.ServerUnreachable, false)]
    [TestCase(SourceConnectionTestKind.TlsFailed, false)]
    [TestCase(SourceConnectionTestKind.Failed, false)]
    public async Task Everything_but_a_rejected_login_saves_a_new_account_and_says_whether_the_mailbox_was_verified(
        SourceConnectionTestKind answer, bool verified)
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        MailServerAnswers(answer);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        outcome.AccountId.ShouldNotBeNull();
        outcome.Renewed.ShouldBeFalse();
        outcome.MailboxVerified.ShouldBe(verified);
        await _repository.Received(1).AddAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>());
        LogShowsNoSecret();
    }

    [TestCase(SourceConnectionTestKind.Connected, true)]
    [TestCase(SourceConnectionTestKind.ServerUnreachable, false)]
    public async Task Everything_but_a_rejected_login_saves_a_renewal_and_says_whether_the_mailbox_was_verified(
        SourceConnectionTestKind answer, bool verified)
    {
        var accountId = Guid.NewGuid();
        var signIn = Hold(accountId);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        MailServerAnswers(answer);
        _repository.SaveRenewedSignInAsync(accountId, Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(true);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        outcome.AccountId.ShouldBe(accountId);
        outcome.Renewed.ShouldBeTrue();
        outcome.MailboxVerified.ShouldBe(verified);
        await _repository.Received(1).SaveRenewedSignInAsync(accountId, Arg.Any<string>(), verified, Arg.Any<CancellationToken>());
        LogShowsNoSecret();
    }

    [TestCase(SourceAuthKind.Password, "OUTLOOK.office365.com", " SomeOne@Outlook.com ")]
    [TestCase(SourceAuthKind.MicrosoftOAuth, MicrosoftMailboxDefaults.ImapHost, MailboxAddress)]
    public async Task A_new_account_for_a_mailbox_that_already_has_an_account_is_refused_whatever_kind_the_existing_one_is(
        SourceAuthKind existingKind, string existingHost, string existingUserName)
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([ExistingAccount(existingKind, existingHost, existingUserName)]);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.AccountAlreadyExists);
        outcome.AccountId.ShouldBeNull();
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        _store.Find(signIn.Id).ShouldBeNull();
        _tokenCache.LockCount.ShouldBe(0);
        LogShowsNoSecret();
    }

    [Test]
    public async Task The_same_user_name_on_another_mail_server_is_not_a_duplicate()
    {
        var signIn = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([ExistingAccount(SourceAuthKind.Password, "imap.example.org", MailboxAddress)]);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
    }

    [Test]
    public async Task Two_sign_ins_for_the_same_new_mailbox_that_finish_together_create_exactly_one_account()
    {
        var accounts = new List<SourceAccount>();
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            var snapshot = accounts.ToList();
            await Task.Delay(TimeSpan.FromMilliseconds(DatabaseLatencyMilliseconds));
            return snapshot;
        });
        _repository.AddAsync(Arg.Do<SourceAccount>(accounts.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var probeGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _tester.TestAsync(Arg.Any<SourceAccount>(), Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await probeGate.Task;
                return SourceConnectionTestResult.Connected(MessageCount);
            });
        var first = Hold(null);
        var second = Hold(null);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));

        var firstRun = _handler.Handle(new CompleteMicrosoftSignInCommand(first.Id), CancellationToken.None);
        var secondRun = _handler.Handle(new CompleteMicrosoftSignInCommand(second.Id), CancellationToken.None);
        probeGate.SetResult();
        var outcomes = await Task.WhenAll(firstRun, secondRun).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));

        outcomes.Count(outcome => outcome.Result == CompleteMicrosoftSignInResult.Completed).ShouldBe(1);
        outcomes.Count(outcome => outcome.Result == CompleteMicrosoftSignInResult.AccountAlreadyExists).ShouldBe(1);
        accounts.Count.ShouldBe(1);
        _tokenCache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task An_open_link_sign_in_goes_to_the_consent_completer_and_never_to_the_mailbox_store()
    {
        var accountId = Guid.NewGuid();
        var signIn = HoldOpenLinks(accountId);
        var tokens = new MicrosoftTokens(AccessToken, RefreshToken, TokenLifetimeSeconds);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(tokens));
        _openLinkConsent.CompleteAsync(Arg.Any<PendingMicrosoftSignIn>(), Arg.Any<MicrosoftTokens>())
            .Returns(new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Completed, accountId, true, true, true));

        await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        await _openLinkConsent.Received(1).CompleteAsync(
            Arg.Is<PendingMicrosoftSignIn>(held => held.Id == signIn.Id && held.Purpose == MicrosoftSignInPurpose.OpenLinks),
            Arg.Is<MicrosoftTokens>(issued => issued.RefreshToken == RefreshToken && issued.AccessToken == AccessToken));
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
        await _repository.DidNotReceiveWithAnyArgs().SaveRenewedSignInAsync(default, default!, default, default);
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Test]
    public async Task A_mailbox_sign_in_never_reaches_the_consent_completer()
    {
        var signIn = Hold(Guid.NewGuid());
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken, TokenLifetimeSeconds)));
        _repository.SaveRenewedSignInAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(true);

        await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        await _openLinkConsent.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!);
        await _repository.Received(1).SaveRenewedSignInAsync(signIn.AccountId!.Value, Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_renewed_mailbox_sign_in_drops_the_cached_graph_token()
    {
        var accountId = Guid.NewGuid();
        var signIn = Hold(accountId);
        _graphTokens.Store(accountId, "graph-token-marker", TokenLifetimeSeconds, "graph-source-marker");
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken, TokenLifetimeSeconds)));
        _repository.SaveRenewedSignInAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(true);

        await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        _graphTokens.TryGet(accountId).ShouldBeNull();
    }

    [Test]
    public async Task An_expired_open_link_sign_in_ends_and_changes_nothing()
    {
        var signIn = HoldOpenLinks(Guid.NewGuid());
        _clock.UtcNow.Returns(Now.AddSeconds(LifetimeSeconds));

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Expired);
        _store.Find(signIn.Id).ShouldBeNull();
        await _openLinkConsent.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!);
        await _tokenClient.DidNotReceiveWithAnyArgs().PollDeviceCodeAsync(default!, default);
    }

    private PendingMicrosoftSignIn HoldOpenLinks(Guid accountId)
    {
        var signIn = new PendingMicrosoftSignIn
        {
            Id = Guid.NewGuid(), DeviceCode = DeviceCode, DisplayName = DisplayName, MailboxAddress = MailboxAddress, AccountId = accountId,
            Purpose = MicrosoftSignInPurpose.OpenLinks, ExpiresUtc = Now.AddSeconds(LifetimeSeconds), IntervalSeconds = IntervalSeconds,
            NextPollUtc = Now.AddSeconds(IntervalSeconds),
        };
        _store.TryAdd(signIn, Now).ShouldBeTrue();
        return signIn;
    }

    private PendingMicrosoftSignIn Hold(Guid? accountId)
    {
        var signIn = new PendingMicrosoftSignIn
        {
            Id = Guid.NewGuid(), DeviceCode = DeviceCode, DisplayName = DisplayName, MailboxAddress = MailboxAddress, AccountId = accountId,
            ExpiresUtc = Now.AddSeconds(LifetimeSeconds), IntervalSeconds = IntervalSeconds, NextPollUtc = Now.AddSeconds(IntervalSeconds),
        };
        _store.TryAdd(signIn, Now).ShouldBeTrue();
        return signIn;
    }

    private void MailServerAnswers(SourceConnectionTestKind kind) =>
        _tester.TestAsync(Arg.Any<SourceAccount>(), Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>())
            .Returns(kind == SourceConnectionTestKind.Connected
                ? SourceConnectionTestResult.Connected(MessageCount)
                : SourceConnectionTestResult.Failure(kind));

    private static SourceAccount ExistingAccount(SourceAuthKind authKind, string host, string userName) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Existing", Host = host, UserName = userName,
        Folder = "INBOX",
    };

    private void PollAnswers(MicrosoftTokenPollResult result) =>
        _tokenClient.PollDeviceCodeAsync(DeviceCode, Arg.Any<CancellationToken>()).Returns(result);

    private void LogShowsNoSecret()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { DeviceCode, AccessToken, RefreshToken })
        {
            logged.ShouldNotContain(secret);
        }
    }
}
