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
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The Graph token of a Microsoft mailbox is refreshed under the mailbox's own refresh lock, rotates the one stored refresh token by
/// the same conditional write, lives in its own cache, and a refused Graph refresh never stops the mailbox (decisions D11, D12).
/// </summary>
[TestFixture]
public class MicrosoftGraphTokenResolverTests
{
    private const string RefreshToken = "graph-refresh-marker-1a2b";
    private const string RotatedRefreshToken = "graph-rotated-marker-3c4d";
    private const string GraphAccessToken = "graph-access-marker-5e6f";
    private const int TokenLifetimeSeconds = 3600;
    private const int LockWaitMilliseconds = 100;

    private static readonly DateTimeOffset Now = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);

    private InMemorySourceAccountRepository _repository = null!;
    private DataProtectionSecretProtector _protector = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private InMemoryMicrosoftAccessTokenCache _mailboxCache = null!;
    private InMemoryMicrosoftGraphTokenCache _graphCache = null!;
    private LogCapture _logs = null!;
    private MicrosoftGraphTokenResolver _resolver = null!;

    [SetUp]
    public void SetUp()
    {
        var time = new AdjustableTimeProvider(Now);
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _mailboxCache = new InMemoryMicrosoftAccessTokenCache(time);
        _graphCache = new InMemoryMicrosoftGraphTokenCache(time);
        _logs = new LogCapture();
        _resolver = new MicrosoftGraphTokenResolver(
            _repository, _protector, _tokenClient, _mailboxCache, _graphCache,
            Options.Create(new MicrosoftSignInOptions { ClientId = "11111111-2222-3333-4444-555555555555" }),
            new CapturingLogger<MicrosoftGraphTokenResolver>(_logs));
    }

    [Test]
    public async Task A_cached_graph_token_is_given_without_asking_microsoft()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        _graphCache.Store(account.Id, GraphAccessToken, TokenLifetimeSeconds);

        var resolution = await _resolver.ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(GraphTokenStatus.Resolved);
        resolution.AccessToken.ShouldBe(GraphAccessToken);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshForGraphAsync(default!, default);
    }

    [Test]
    public async Task A_refresh_uses_the_graph_scope_rotates_the_stored_token_and_caches_only_the_graph_token()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, RotatedRefreshToken, TokenLifetimeSeconds)));

        var resolution = await _resolver.ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(GraphTokenStatus.Resolved);
        resolution.AccessToken.ShouldBe(GraphAccessToken);
        await _tokenClient.Received(1).RefreshForGraphAsync(RefreshToken, Arg.Any<CancellationToken>());
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        _protector.Unprotect(_repository.Read(account.Id).ProtectedSecret).ShouldBe(RotatedRefreshToken);
        _graphCache.TryGet(account.Id).ShouldBe(GraphAccessToken);
        _mailboxCache.TryGet(account.Id).ShouldBeNull();
        LogShowsNoToken();
    }

    [Test]
    public async Task A_rejected_graph_refresh_marks_only_the_open_links_for_renewal()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected));

        var resolution = await _resolver.ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(GraphTokenStatus.NeedsRenewal);
        var stored = _repository.Read(account.Id);
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.NeedsRenewal);
        stored.NeedsSignIn.ShouldBeFalse();
        _repository.Calls.ShouldNotContain(call => call.StartsWith("MarkNeedsSignIn", StringComparison.Ordinal));
        LogShowsNoToken();
    }

    [TestCase(MailOpenLinkState.NotSetUp)]
    [TestCase(MailOpenLinkState.NeedsRenewal)]
    public async Task Open_links_that_are_not_enabled_need_renewal_without_asking_microsoft(MailOpenLinkState state)
    {
        var account = await AddAsync(state);

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.NeedsRenewal);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshForGraphAsync(default!, default);
    }

    [Test]
    public async Task A_mailbox_that_needs_a_new_sign_in_is_not_refreshed()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled, needsSignIn: true);

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.SignInRequired);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshForGraphAsync(default!, default);
    }

    [Test]
    public async Task A_failed_refresh_is_unavailable_and_changes_nothing()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed));

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.Unavailable);
        _repository.Read(account.Id).MailOpenLinkState.ShouldBe(MailOpenLinkState.Enabled);
        _protector.Unprotect(_repository.Read(account.Id).ProtectedSecret).ShouldBe(RefreshToken);
    }

    [Test]
    public async Task A_secret_replaced_during_the_refresh_discards_the_result()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        _tokenClient.RefreshForGraphAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            var current = _repository.Read(account.Id);
            await _repository.SaveRotatedSecretAsync(account.Id, current.ProtectedSecret, _protector.Protect("renewed-meanwhile"), CancellationToken.None);
            return MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, RotatedRefreshToken, TokenLifetimeSeconds));
        });

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.Unavailable);
        _graphCache.TryGet(account.Id).ShouldBeNull();
        _protector.Unprotect(_repository.Read(account.Id).ProtectedSecret).ShouldBe("renewed-meanwhile");
    }

    [Test]
    public async Task The_refresh_waits_for_the_mailbox_refresh_lock()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, null, TokenLifetimeSeconds)));
        var lease = await _mailboxCache.LockAsync(account.Id, CancellationToken.None);

        var resolving = _resolver.ResolveAsync(account, CancellationToken.None);
        await Task.Delay(LockWaitMilliseconds);

        resolving.IsCompleted.ShouldBeFalse();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshForGraphAsync(default!, default);
        lease.Dispose();
        (await resolving).Status.ShouldBe(GraphTokenStatus.Resolved);
    }

    [Test]
    public async Task Two_concurrent_resolutions_refresh_once()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, RotatedRefreshToken, TokenLifetimeSeconds)));
        var lease = await _mailboxCache.LockAsync(account.Id, CancellationToken.None);

        var first = _resolver.ResolveAsync(account, CancellationToken.None);
        var second = _resolver.ResolveAsync(account, CancellationToken.None);
        lease.Dispose();

        (await first).AccessToken.ShouldBe(GraphAccessToken);
        (await second).AccessToken.ShouldBe(GraphAccessToken);
        await _tokenClient.Received(1).RefreshForGraphAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _repository.Calls.Count(call => call.StartsWith("SaveRotatedSecret", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Test]
    public async Task An_account_deleted_during_the_refresh_is_unavailable_and_caches_nothing()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        _tokenClient.RefreshForGraphAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            await _repository.RemoveAsync(account.Id, CancellationToken.None);
            return MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, RotatedRefreshToken, TokenLifetimeSeconds));
        });

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.Unavailable);
        _graphCache.TryGet(account.Id).ShouldBeNull();
    }

    [Test]
    public async Task A_renewal_mark_from_a_forbidden_answer_uses_the_secret_read_inside_the_lock()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        _graphCache.Store(account.Id, GraphAccessToken, TokenLifetimeSeconds);

        await _resolver.MarkNeedsRenewalAsync(account.Id, CancellationToken.None);

        _repository.Read(account.Id).MailOpenLinkState.ShouldBe(MailOpenLinkState.NeedsRenewal);
        _graphCache.TryGet(account.Id).ShouldBeNull();
    }

    private async Task<SourceAccount> AddAsync(MailOpenLinkState state, bool needsSignIn = false)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Hotmail",
            Host = "outlook.office365.com", Port = 993, UseSsl = true, UserName = "me@hotmail.com", Folder = "INBOX", IsEnabled = true,
            ProtectedSecret = _protector.Protect(RefreshToken), MailOpenLinkState = state, NeedsSignIn = needsSignIn,
            CreatedUtc = Now.UtcDateTime,
        };
        await _repository.AddAsync(account, CancellationToken.None);
        return _repository.Read(account.Id);
    }

    private void GraphRefreshAnswers(MicrosoftTokenRefreshResult result) =>
        _tokenClient.RefreshForGraphAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(result);

    private void LogShowsNoToken()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { RefreshToken, RotatedRefreshToken, GraphAccessToken })
        {
            logged.ShouldNotContain(secret);
        }
    }
}
