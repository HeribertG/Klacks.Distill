// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class MicrosoftSignInRenewalRaceTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const string DeviceCode = "device-code-marker-9a1b";
    private const string OldRefreshToken = "old-refresh-marker-1a2b";
    private const string OldChainRotatedToken = "old-chain-rotated-marker-3c4d";
    private const string RenewedRefreshToken = "renewed-refresh-marker-5e6f";
    private const string OldChainAccessToken = "old-chain-access-marker-7a8b";
    private const string RenewalAccessToken = "renewal-access-marker-9c0d";
    private const int LifetimeSeconds = 3600;
    private const int IntervalSeconds = 5;
    private const int SignInLifetimeSeconds = 900;
    private const int TestTimeoutSeconds = 10;
    private const int MessageCount = 3;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private DataProtectionSecretProtector _protector = null!;
    private InMemoryMicrosoftAccessTokenCache _cache = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private InMemoryPendingSignInStore _store = null!;
    private TaskCompletionSource<MicrosoftTokenRefreshResult> _refresh = null!;

    [SetUp]
    public void SetUp()
    {
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _cache = new InMemoryMicrosoftAccessTokenCache(new AdjustableTimeProvider(new DateTimeOffset(Now)));
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _store = new InMemoryPendingSignInStore();
        _refresh = new TaskCompletionSource<MicrosoftTokenRefreshResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _tokenClient.RefreshAsync(OldRefreshToken, Arg.Any<CancellationToken>()).Returns(_ => _refresh.Task);
        _tokenClient.PollDeviceCodeAsync(DeviceCode, Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(RenewalAccessToken, RenewedRefreshToken)));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_rejection_in_flight_when_the_sign_in_completes_is_stored_before_the_renewal_so_the_flag_ends_up_clear(
        bool conditionalWrites)
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites);
        var account = await SeedAsync(repository);
        var resolving = StartResolving(repository, account);
        var completing = StartCompleting(repository, account.Id);
        completing.IsCompleted.ShouldBeFalse();

        _refresh.SetResult(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected));
        var resolution = await resolving.WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));
        var outcome = await completing.WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        repository.Calls.ShouldBe(["MarkNeedsSignIn:True", "SaveRenewedSignIn:True"]);
        var stored = repository.Read(account.Id);
        stored.NeedsSignIn.ShouldBeFalse();
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(RenewedRefreshToken);
        _cache.TryGet(account.Id).ShouldBeNull();
        _cache.LockCount.ShouldBe(0);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_rotation_in_flight_when_the_sign_in_completes_is_stored_before_the_renewal_so_the_renewed_secret_survives(
        bool conditionalWrites)
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites);
        var account = await SeedAsync(repository);
        var resolving = StartResolving(repository, account);
        var completing = StartCompleting(repository, account.Id);
        completing.IsCompleted.ShouldBeFalse();

        _refresh.SetResult(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(OldChainAccessToken, OldChainRotatedToken, LifetimeSeconds)));
        var resolution = await resolving.WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));
        var outcome = await completing.WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        repository.Calls.ShouldBe(["SaveRotatedSecret:True", "SaveRenewedSignIn:True"]);
        var stored = repository.Read(account.Id);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(RenewedRefreshToken);
        stored.NeedsSignIn.ShouldBeFalse();
        _cache.TryGet(account.Id).ShouldBeNull();
        _cache.LockCount.ShouldBe(0);
    }

    [Test]
    public async Task A_refresh_that_starts_after_the_renewal_uses_the_renewed_secret()
    {
        var repository = new InMemorySourceAccountRepository(true);
        var account = await SeedAsync(repository);
        var staleSnapshot = repository.Read(account.Id);
        _tokenClient.RefreshAsync(RenewedRefreshToken, Arg.Any<CancellationToken>())
            .Returns(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(RenewalAccessToken, RenewedRefreshToken, LifetimeSeconds)));

        await StartCompleting(repository, account.Id).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));
        var resolution = await CreateResolver(repository).ResolveAsync(staleSnapshot, CancellationToken.None);

        resolution.Credential!.Secret.ShouldBe(RenewalAccessToken);
        await _tokenClient.DidNotReceive().RefreshAsync(OldRefreshToken, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_lock_is_not_held_while_the_mail_server_login_is_tried_and_the_renewal_still_lands_last()
    {
        var repository = new InMemorySourceAccountRepository(true);
        var account = await SeedAsync(repository);
        var probe = new TaskCompletionSource<SourceConnectionTestResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completing = StartCompleting(repository, account.Id, MailServer(probe.Task));
        completing.IsCompleted.ShouldBeFalse();
        _cache.LockCount.ShouldBe(0);

        var resolving = StartResolving(repository, account);
        _refresh.SetResult(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(OldChainAccessToken, OldChainRotatedToken, LifetimeSeconds)));
        var resolution = await resolving.WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));
        completing.IsCompleted.ShouldBeFalse();
        probe.SetResult(SourceConnectionTestResult.Connected(MessageCount));
        var outcome = await completing.WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        repository.Calls.ShouldBe(["SaveRotatedSecret:True", "SaveRenewedSignIn:True"]);
        _protector.Unprotect(repository.Read(account.Id).ProtectedSecret).ShouldBe(RenewedRefreshToken);
        _cache.TryGet(account.Id).ShouldBeNull();
        _cache.LockCount.ShouldBe(0);
    }

    private async Task<SourceAccount> SeedAsync(InMemorySourceAccountRepository repository)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Mailbox",
            Host = "outlook.office365.com", Port = 993, UseSsl = true, UserName = "someone@outlook.com",
            ProtectedSecret = _protector.Protect(OldRefreshToken), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        };
        await repository.AddAsync(account, CancellationToken.None);
        return account;
    }

    private Task<MailboxCredentialResolution> StartResolving(InMemorySourceAccountRepository repository, SourceAccount account)
    {
        var resolving = CreateResolver(repository).ResolveAsync(account, CancellationToken.None);
        resolving.IsCompleted.ShouldBeFalse();
        return resolving;
    }

    private Task<CompleteMicrosoftSignInOutcome> StartCompleting(
        InMemorySourceAccountRepository repository, Guid accountId, ISourceConnectionTester? mailServer = null)
    {
        var signIn = new PendingMicrosoftSignIn
        {
            Id = Guid.NewGuid(), DeviceCode = DeviceCode, DisplayName = "Mailbox", MailboxAddress = "someone@outlook.com", AccountId = accountId,
            ExpiresUtc = Now.AddSeconds(SignInLifetimeSeconds), IntervalSeconds = IntervalSeconds, NextPollUtc = Now,
        };
        _store.TryAdd(signIn, Now).ShouldBeTrue();
        var clock = Substitute.For<IDistillClock>();
        clock.UtcNow.Returns(Now);
        var handler = new CompleteMicrosoftSignInCommandHandler(
            repository, _tokenClient, _store, _protector, _cache, mailServer ?? MailServer(), new MailboxCreationLock(), clock,
            new CapturingLogger<CompleteMicrosoftSignInCommandHandler>(new LogCapture()),
            new InMemoryMicrosoftGraphTokenCache(TimeProvider.System), Substitute.For<IOpenLinkConsentCompleter>());
        return handler.Handle(new CompleteMicrosoftSignInCommand(signIn.Id), CancellationToken.None);
    }

    private static ISourceConnectionTester MailServer(Task<SourceConnectionTestResult>? answer = null)
    {
        var tester = Substitute.For<ISourceConnectionTester>();
        tester.TestAsync(Arg.Any<SourceAccount>(), Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>())
            .Returns(_ => answer ?? Task.FromResult(SourceConnectionTestResult.Connected(MessageCount)));
        return tester;
    }

    private MailboxCredentialResolver CreateResolver(InMemorySourceAccountRepository repository) => new(
        repository,
        _protector,
        _tokenClient,
        _cache,
        Options.Create(new MicrosoftSignInOptions { ClientId = ClientId }),
        new CapturingLogger<MailboxCredentialResolver>(new LogCapture()));
}
