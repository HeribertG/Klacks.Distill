// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class MailboxCredentialResolverTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const string Password = "mailbox-secret-5d41402a";
    private const string RefreshToken = "refresh-token-marker-4e5f";
    private const string OtherRefreshToken = "other-refresh-marker-1f2e";
    private const string RotatedRefreshToken = "rotated-refresh-marker-6a7b";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string OtherAccessToken = "other-access-marker-3d4c";
    private const string NotProtected = "not-a-protected-value";
    private const string StorageFailure = "storage-failure-marker-8e9f";
    private const int LifetimeSeconds = 3600;
    private const int SafetyMarginSeconds = 300;
    private const int TestTimeoutSeconds = 10;

    private static readonly DateTimeOffset Start = new(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);

    private ISourceAccountRepository _accounts = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private DataProtectionSecretProtector _protector = null!;
    private AdjustableTimeProvider _time = null!;
    private InMemoryMicrosoftAccessTokenCache _cache = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _accounts = Substitute.For<ISourceAccountRepository>();
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _time = new AdjustableTimeProvider(Start);
        _cache = new InMemoryMicrosoftAccessTokenCache(_time);
        _logs = new LogCapture();
        _accounts.SaveRotatedSecretAsync(default, default!, default!, default).ReturnsForAnyArgs(true);
        _accounts.MarkNeedsSignInAsync(default, default!, default).ReturnsForAnyArgs(true);
    }

    [Test]
    public async Task A_password_account_gets_its_decrypted_password_and_microsoft_is_not_asked()
    {
        var account = NewAccount(SourceAuthKind.Password, _protector.Protect(Password));

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.IsAccessToken.ShouldBeFalse();
        resolution.Credential.Secret.ShouldBe(Password);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_password_that_cannot_be_decrypted_is_unreadable()
    {
        var resolution = await CreateResolver().ResolveAsync(NewAccount(SourceAuthKind.Password, NotProtected), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Unreadable);
        resolution.Credential.ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_refresh_token_that_cannot_be_decrypted_asks_for_a_new_sign_in_without_setting_the_flag_or_asking_microsoft()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, NotProtected);

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        _cache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task A_microsoft_account_that_needs_a_sign_in_is_not_refreshed_and_drops_its_cached_token()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken), needsSignIn: true);
        _cache.Store(account.Id, AccessToken, LifetimeSeconds);

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
        _cache.TryGet(account.Id).ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task Without_a_client_id_a_microsoft_account_is_not_refreshed()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));

        var resolution = await CreateResolver(string.Empty).ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInNotConfigured);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_refresh_gives_an_access_token_credential_and_an_unchanged_refresh_token_is_not_saved()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RefreshToken, LifetimeSeconds)));

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.IsAccessToken.ShouldBeTrue();
        resolution.Credential.Secret.ShouldBe(AccessToken);
        await _accounts.DidNotReceiveWithAnyArgs().SaveRotatedSecretAsync(default, default!, default!, default);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_rotated_refresh_token_replaces_the_stored_one_encrypted_and_its_save_cannot_be_cancelled()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RotatedRefreshToken, LifetimeSeconds)));
        using var pass = new CancellationTokenSource();

        await CreateResolver().ResolveAsync(account, pass.Token);

        await _accounts.Received(1).SaveRotatedSecretAsync(
            account.Id,
            account.ProtectedSecret,
            Arg.Is<string>(value => !value.Contains(RotatedRefreshToken) && _protector.Unprotect(value) == RotatedRefreshToken),
            Arg.Is<CancellationToken>(token => !token.CanBeCanceled));
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        LogShowsNoSecret();
    }

    [Test]
    public async Task When_a_rotated_refresh_token_cannot_be_stored_the_access_token_is_neither_returned_nor_cached_and_the_lock_is_free()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RotatedRefreshToken, LifetimeSeconds)));
        _accounts.SaveRotatedSecretAsync(account.Id, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException(StorageFailure));

        await Should.ThrowAsync<InvalidOperationException>(() => CreateResolver().ResolveAsync(account, CancellationToken.None));

        _cache.TokenCount.ShouldBe(0);
        _cache.LockCount.ShouldBe(0);
        _accounts.SaveRotatedSecretAsync(account.Id, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var next = await CreateResolver().ResolveAsync(account, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));
        next.Credential!.Secret.ShouldBe(AccessToken);
        await _tokenClient.Received(2).RefreshAsync(RefreshToken, Arg.Any<CancellationToken>());
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_refresh_whose_application_microsoft_rejects_reports_the_rejected_application_and_asks_for_no_new_sign_in()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.ClientRejected));

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInAppRejected);
        resolution.Credential.ShouldBeNull();
        _cache.TokenCount.ShouldBe(0);
        _cache.LockCount.ShouldBe(0);
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        await _accounts.DidNotReceiveWithAnyArgs().SaveRotatedSecretAsync(default, default!, default!, default);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_rotated_refresh_token_is_saved_only_against_the_secret_the_refresh_used_and_a_superseded_account_gets_no_token()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RotatedRefreshToken, LifetimeSeconds)));
        _accounts.SaveRotatedSecretAsync(account.Id, account.ProtectedSecret, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInServiceUnreachable);
        resolution.Credential.ShouldBeNull();
        _cache.TokenCount.ShouldBe(0);
        _cache.LockCount.ShouldBe(0);
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_rejection_is_stored_only_against_the_secret_the_refresh_used_and_a_superseded_account_is_not_flagged_by_it()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected));
        _accounts.MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, Arg.Any<CancellationToken>()).Returns(false);

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInServiceUnreachable);
        resolution.Credential.ShouldBeNull();
        _cache.TokenCount.ShouldBe(0);
        await _accounts.Received(1).MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, Arg.Any<CancellationToken>());
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_refresh_without_a_new_refresh_token_saves_nothing()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, null, LifetimeSeconds)));

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Credential!.Secret.ShouldBe(AccessToken);
        await _accounts.DidNotReceiveWithAnyArgs().SaveRotatedSecretAsync(default, default!, default!, default);
    }

    [Test]
    public async Task Two_resolutions_within_the_lifetime_make_one_refresh_call()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RefreshToken, LifetimeSeconds)));

        var first = await CreateResolver().ResolveAsync(account, CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(LifetimeSeconds - SafetyMarginSeconds - 1));
        var second = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        first.Credential!.Secret.ShouldBe(AccessToken);
        second.Credential!.Secret.ShouldBe(AccessToken);
        await _tokenClient.Received(1).RefreshAsync(RefreshToken, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_resolution_after_the_safety_margin_refreshes_again()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RefreshToken, LifetimeSeconds)));

        await CreateResolver().ResolveAsync(account, CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(LifetimeSeconds - SafetyMarginSeconds));
        await CreateResolver().ResolveAsync(account, CancellationToken.None);

        await _tokenClient.Received(2).RefreshAsync(RefreshToken, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_token_the_mail_server_rejected_is_dropped_so_the_next_resolution_refreshes()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, null, LifetimeSeconds)));
        var resolver = CreateResolver();
        await resolver.ResolveAsync(account, CancellationToken.None);

        resolver.DiscardRejectedAccessToken(account.Id);

        _cache.TryGet(account.Id).ShouldBeNull();
        await resolver.ResolveAsync(account, CancellationToken.None);
        await _tokenClient.Received(2).RefreshAsync(RefreshToken, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_rejected_refresh_marks_the_account_and_asks_for_a_new_sign_in()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected));

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
        await _accounts.Received(1).MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, Arg.Any<CancellationToken>());
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_rejected_refresh_clears_the_cache_entry_of_the_account()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected));
        var cache = Substitute.For<IMicrosoftAccessTokenCache>();
        cache.TryGet(account.Id).Returns((string?)null);
        cache.LockAsync(account.Id, Arg.Any<CancellationToken>()).Returns(Substitute.For<IDisposable>());

        await CreateResolver(cache: cache).ResolveAsync(account, CancellationToken.None);

        cache.Received(1).Forget(account.Id);
        cache.DidNotReceiveWithAnyArgs().Store(default, default!, default);
    }

    [Test]
    public async Task A_failed_refresh_reports_the_service_as_unreachable_and_marks_nothing()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        RefreshAnswers(RefreshToken, MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed));

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInServiceUnreachable);
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        await _accounts.DidNotReceiveWithAnyArgs().SaveRotatedSecretAsync(default, default!, default!, default);
        _cache.TokenCount.ShouldBe(0);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_refresh_that_throws_or_is_cancelled_releases_the_lock_and_the_next_resolution_is_not_blocked()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        using var pass = new CancellationTokenSource();
        var hanging = new TaskCompletionSource<MicrosoftTokenRefreshResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(
            _ => throw new InvalidOperationException(StorageFailure),
            _ => hanging.Task.WaitAsync(pass.Token),
            _ => Task.FromResult(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, null, LifetimeSeconds))));

        await Should.ThrowAsync<InvalidOperationException>(() => CreateResolver().ResolveAsync(account, CancellationToken.None));
        _cache.LockCount.ShouldBe(0);

        var cancelled = CreateResolver().ResolveAsync(account, pass.Token);
        await pass.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => cancelled);
        _cache.LockCount.ShouldBe(0);

        var next = await CreateResolver().ResolveAsync(account, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));
        next.Credential!.Secret.ShouldBe(AccessToken);
        _cache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task Two_concurrent_resolutions_for_one_account_make_one_refresh_call_and_get_the_same_token()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        var slowRefresh = new TaskCompletionSource<MicrosoftTokenRefreshResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(_ => slowRefresh.Task);

        var first = CreateResolver().ResolveAsync(account, CancellationToken.None);
        var second = CreateResolver().ResolveAsync(account, CancellationToken.None);
        first.IsCompleted.ShouldBeFalse();
        second.IsCompleted.ShouldBeFalse();
        slowRefresh.SetResult(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RotatedRefreshToken, LifetimeSeconds)));
        var results = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));

        results.ShouldAllBe(resolution => resolution.Credential!.Secret == AccessToken);
        await _tokenClient.Received(1).RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _cache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task A_caller_that_waited_for_the_lock_and_finds_the_flag_set_does_not_refresh_and_asks_for_a_new_sign_in()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        var slowRefresh = new TaskCompletionSource<MicrosoftTokenRefreshResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(_ => slowRefresh.Task);
        var first = CreateResolver().ResolveAsync(account, CancellationToken.None);
        var second = CreateResolver().ResolveAsync(account, CancellationToken.None);
        second.IsCompleted.ShouldBeFalse();
        var flagged = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken), needsSignIn: true);
        flagged.Id = account.Id;
        _accounts.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(flagged);

        slowRefresh.SetResult(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed));
        var results = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));

        results[0].Status.ShouldBe(MailboxCredentialStatus.SignInServiceUnreachable);
        results[1].Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        await _tokenClient.Received(1).RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _cache.TokenCount.ShouldBe(0);
        _cache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task A_caller_that_waited_for_the_lock_and_finds_the_account_deleted_does_not_refresh_and_reports_it_unreadable()
    {
        var account = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        var slowRefresh = new TaskCompletionSource<MicrosoftTokenRefreshResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(_ => slowRefresh.Task);
        var first = CreateResolver().ResolveAsync(account, CancellationToken.None);
        var second = CreateResolver().ResolveAsync(account, CancellationToken.None);
        second.IsCompleted.ShouldBeFalse();
        _accounts.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns((SourceAccount?)null);

        slowRefresh.SetResult(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed));
        var results = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));

        results[1].Status.ShouldBe(MailboxCredentialStatus.Unreadable);
        results[1].Credential.ShouldBeNull();
        await _tokenClient.Received(1).RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _cache.TokenCount.ShouldBe(0);
        _cache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task Two_different_accounts_are_not_serialised_against_each_other()
    {
        var slow = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(RefreshToken));
        var fast = NewAccount(SourceAuthKind.MicrosoftOAuth, _protector.Protect(OtherRefreshToken));
        var slowRefresh = new TaskCompletionSource<MicrosoftTokenRefreshResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _tokenClient.RefreshAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(_ => slowRefresh.Task);
        RefreshAnswers(OtherRefreshToken, MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(OtherAccessToken, null, LifetimeSeconds)));

        var slowResolution = CreateResolver().ResolveAsync(slow, CancellationToken.None);
        var fastResolution = await CreateResolver().ResolveAsync(fast, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));

        fastResolution.Credential!.Secret.ShouldBe(OtherAccessToken);
        slowResolution.IsCompleted.ShouldBeFalse();
        slowRefresh.SetResult(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, null, LifetimeSeconds)));
        (await slowResolution.WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds))).Credential!.Secret.ShouldBe(AccessToken);
    }

    private MailboxCredentialResolver CreateResolver(string clientId = ClientId, IMicrosoftAccessTokenCache? cache = null) => new(
        _accounts,
        _protector,
        _tokenClient,
        cache ?? _cache,
        Options.Create(new MicrosoftSignInOptions { ClientId = clientId }),
        new CapturingLogger<MailboxCredentialResolver>(_logs));

    private void RefreshAnswers(string refreshToken, MicrosoftTokenRefreshResult result) =>
        _tokenClient.RefreshAsync(refreshToken, Arg.Any<CancellationToken>()).Returns(result);

    private void LogShowsNoSecret()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { Password, RefreshToken, RotatedRefreshToken, AccessToken, StorageFailure })
        {
            logged.ShouldNotContain(secret);
        }
    }

    private SourceAccount NewAccount(SourceAuthKind authKind, string protectedSecret, bool needsSignIn = false)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Mailbox", Host = "outlook.office365.com",
            Port = 993, UseSsl = true, UserName = "someone@outlook.com", ProtectedSecret = protectedSecret, Folder = "INBOX",
            IsEnabled = true, NeedsSignIn = needsSignIn,
        };
        _accounts.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        return account;
    }
}
