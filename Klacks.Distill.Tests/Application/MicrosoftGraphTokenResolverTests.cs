// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Telegram;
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
        _graphCache.Store(account.Id, GraphAccessToken, TokenLifetimeSeconds, account.ProtectedSecret);

        var resolution = await _resolver.ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(GraphTokenStatus.Resolved);
        resolution.AccessToken.ShouldBe(GraphAccessToken);
        resolution.UsedProtectedSecret.ShouldBe(account.ProtectedSecret);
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
        var storedSecret = _repository.Read(account.Id).ProtectedSecret;
        _protector.Unprotect(storedSecret).ShouldBe(RotatedRefreshToken);
        resolution.UsedProtectedSecret.ShouldBe(storedSecret);
        var cached = _graphCache.TryGet(account.Id).ShouldNotBeNull();
        cached.AccessToken.ShouldBe(GraphAccessToken);
        cached.UsedProtectedSecret.ShouldBe(storedSecret);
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

    [TestCase(MicrosoftTokenRefreshKind.Failed, GraphTokenStatus.Unavailable)]
    [TestCase(MicrosoftTokenRefreshKind.ClientRejected, GraphTokenStatus.AppRejected)]
    public async Task A_failed_refresh_says_why_and_changes_nothing(MicrosoftTokenRefreshKind kind, GraphTokenStatus expected)
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Of(kind));

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(expected);
        _repository.Read(account.Id).MailOpenLinkState.ShouldBe(MailOpenLinkState.Enabled);
        _repository.Read(account.Id).NeedsSignIn.ShouldBeFalse();
        _protector.Unprotect(_repository.Read(account.Id).ProtectedSecret).ShouldBe(RefreshToken);
        _graphCache.TryGet(account.Id).ShouldBeNull();
        LogShowsNoToken();
    }

    [Test]
    public async Task A_rejected_application_id_is_asked_again_at_the_next_open_and_works_once_the_id_is_right()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.ClientRejected));
        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.AppRejected);

        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, RefreshToken, TokenLifetimeSeconds)));

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.Resolved);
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
    public async Task An_account_deleted_during_a_refresh_without_a_rotated_token_keeps_no_graph_token()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        var delete = new DeleteSourceAccountCommandHandler(
            _repository, _mailboxCache, _graphCache, Substitute.For<IChatNameCache>(),
            TelegramAccountSessions.Create(
                new FakeTelegram(), _repository, Substitute.For<IMailboxCredentialResolver>(), Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(_repository));
        Task<DeleteSourceAccountOutcome>? deleting = null;
        _tokenClient.RefreshForGraphAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            deleting = delete.Handle(new DeleteSourceAccountCommand(account.Id), CancellationToken.None);
            return MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, null, TokenLifetimeSeconds));
        });

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.Resolved);
        (await deleting.ShouldNotBeNull()).Removed.ShouldBeTrue();

        _graphCache.TryGet(account.Id).ShouldBeNull();
    }

    [Test]
    public async Task A_renewal_mark_from_a_forbidden_answer_uses_the_secret_the_graph_token_came_from()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, null, TokenLifetimeSeconds)));
        var forbidden = await _resolver.ResolveAsync(account, CancellationToken.None);
        _graphCache.TryGet(account.Id).ShouldNotBeNull();

        await _resolver.MarkNeedsRenewalAsync(account.Id, forbidden, CancellationToken.None);

        _repository.Read(account.Id).MailOpenLinkState.ShouldBe(MailOpenLinkState.NeedsRenewal);
        _graphCache.TryGet(account.Id).ShouldBeNull();
    }

    [Test]
    public async Task A_rejected_refresh_after_the_open_links_stopped_being_enabled_needs_renewal_and_says_no_secret_changed()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        _tokenClient.RefreshForGraphAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            await _repository.MarkOpenLinksNeedRenewalAsync(account.Id, account.ProtectedSecret, CancellationToken.None);
            return MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected);
        });

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.NeedsRenewal);
        string.Join("\n", _logs.AllText).ShouldNotContain("changed during the Graph refresh");
        _repository.Read(account.Id).ProtectedSecret.ShouldBe(account.ProtectedSecret);
    }

    [Test]
    public async Task A_rejected_refresh_for_an_account_removed_meanwhile_is_unavailable_and_says_so()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        _tokenClient.RefreshForGraphAsync(RefreshToken, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            await _repository.RemoveAsync(account.Id, CancellationToken.None);
            return MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected);
        });

        (await _resolver.ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(GraphTokenStatus.Unavailable);
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldContain("was removed during the Graph refresh");
        logged.ShouldNotContain("changed during the Graph refresh");
        _graphCache.TryGet(account.Id).ShouldBeNull();
    }

    [Test]
    public async Task A_forbidden_answer_to_a_token_of_an_older_sign_in_leaves_a_fresh_open_link_setup_enabled()
    {
        var account = await AddAsync(MailOpenLinkState.Enabled);
        GraphRefreshAnswers(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphAccessToken, null, TokenLifetimeSeconds)));
        var older = await _resolver.ResolveAsync(account, CancellationToken.None);
        older.Status.ShouldBe(GraphTokenStatus.Resolved);
        var freshSecret = _protector.Protect("fresh-setup-marker-7a8b");
        (await _repository.SaveOpenLinkSignInAsync(account.Id, account.ProtectedSecret, freshSecret, CancellationToken.None)).ShouldBeTrue();

        await _resolver.MarkNeedsRenewalAsync(account.Id, older, CancellationToken.None);

        var stored = _repository.Read(account.Id);
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.Enabled);
        stored.ProtectedSecret.ShouldBe(freshSecret);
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
