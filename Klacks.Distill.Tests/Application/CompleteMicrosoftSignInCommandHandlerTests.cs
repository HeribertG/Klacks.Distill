// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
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

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private ISourceAccountRepository _repository = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private InMemoryPendingSignInStore _store = null!;
    private DataProtectionSecretProtector _protector = null!;
    private InMemoryMicrosoftAccessTokenCache _tokenCache = null!;
    private IDistillClock _clock = null!;
    private LogCapture _logs = null!;
    private CompleteMicrosoftSignInCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ISourceAccountRepository>();
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _store = new InMemoryPendingSignInStore();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _tokenCache = new InMemoryMicrosoftAccessTokenCache(new AdjustableTimeProvider(new DateTimeOffset(Now)));
        _clock = Substitute.For<IDistillClock>();
        _clock.UtcNow.Returns(Now.AddSeconds(IntervalSeconds));
        _logs = new LogCapture();
        _handler = new CompleteMicrosoftSignInCommandHandler(
            _repository, _tokenClient, _store, _protector, _tokenCache, _clock,
            new CapturingLogger<CompleteMicrosoftSignInCommandHandler>(_logs));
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
        await _repository.DidNotReceiveWithAnyArgs().SaveRenewedSignInAsync(default, default!, default);
    }

    [Test]
    public async Task A_renewed_sign_in_stores_the_token_for_the_same_account_and_drops_its_cached_access_token()
    {
        var accountId = Guid.NewGuid();
        var signIn = Hold(accountId);
        PollAnswers(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        _repository.SaveRenewedSignInAsync(accountId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _tokenCache.Store(accountId, "old-chain-access-token", TokenLifetimeSeconds);

        var outcome = await _handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        outcome.AccountId.ShouldBe(accountId);
        await _repository.Received(1).SaveRenewedSignInAsync(
            accountId, Arg.Is<string>(value => _protector.Unprotect(value) == RefreshToken), Arg.Any<CancellationToken>());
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
        _repository.SaveRenewedSignInAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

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
