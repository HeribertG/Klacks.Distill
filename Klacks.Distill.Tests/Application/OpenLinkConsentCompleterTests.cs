// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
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

/// <summary>
/// An open-link sign-in changes the stored secret only after the new refresh token gave an IMAP token that the fixed Microsoft mail
/// server accepted for this mailbox; the write happens inside the mailbox's refresh lock (decisions D9, D10).
/// </summary>
[TestFixture]
public class OpenLinkConsentCompleterTests
{
    private const string OldRefreshToken = "old-refresh-marker-1111";
    private const string GraphRefreshToken = "graph-refresh-marker-2222";
    private const string ImapRotatedRefreshToken = "imap-rotated-marker-3333";
    private const string GraphAccessToken = "graph-access-marker-4444";
    private const string ImapAccessToken = "imap-access-marker-5555";
    private const int TokenLifetimeSeconds = 3600;
    private const int MessageCount = 2;
    private const int LockWaitMilliseconds = 100;

    private static readonly DateTimeOffset Now = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);

    private InMemorySourceAccountRepository _repository = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private ISourceConnectionTester _tester = null!;
    private InMemoryPendingSignInStore _store = null!;
    private DataProtectionSecretProtector _protector = null!;
    private InMemoryMicrosoftAccessTokenCache _mailboxCache = null!;
    private InMemoryMicrosoftGraphTokenCache _graphCache = null!;
    private LogCapture _logs = null!;
    private OpenLinkConsentCompleter _completer = null!;

    [SetUp]
    public void SetUp()
    {
        var time = new AdjustableTimeProvider(Now);
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _tester = Substitute.For<ISourceConnectionTester>();
        _store = new InMemoryPendingSignInStore();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _mailboxCache = new InMemoryMicrosoftAccessTokenCache(time);
        _graphCache = new InMemoryMicrosoftGraphTokenCache(time);
        _logs = new LogCapture();
        _completer = new OpenLinkConsentCompleter(
            _repository, _tokenClient, _store, _protector, _mailboxCache, _graphCache, _tester,
            new CapturingLogger<OpenLinkConsentCompleter>(_logs));
        ImapRedemptionAnswers(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(ImapAccessToken, ImapRotatedRefreshToken, TokenLifetimeSeconds)));
        MailServerAnswers(SourceConnectionTestResult.Connected(MessageCount));
    }

    [Test]
    public async Task A_proven_sign_in_stores_the_newest_refresh_token_enables_open_links_and_caches_the_graph_token()
    {
        var account = await AddAsync();
        var signIn = Hold(account.Id);

        var outcome = await _completer.CompleteAsync(signIn, GraphTokens());

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        outcome.AccountId.ShouldBe(account.Id);
        outcome.OpenLinksEnabled.ShouldBeTrue();
        outcome.MailboxVerified.ShouldBeTrue();
        var stored = _repository.Read(account.Id);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(ImapRotatedRefreshToken);
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.Enabled);
        stored.NeedsSignIn.ShouldBeFalse();
        var cached = _graphCache.TryGet(account.Id).ShouldNotBeNull();
        cached.AccessToken.ShouldBe(GraphAccessToken);
        cached.UsedProtectedSecret.ShouldBe(stored.ProtectedSecret);
        _mailboxCache.TryGet(account.Id).ShouldBeNull();
        await _tokenClient.Received(1).RefreshAsync(GraphRefreshToken, Arg.Any<CancellationToken>());
        await _tester.Received(1).TestAsync(
            Arg.Is<SourceAccount>(probe => probe.Host == "outlook.office365.com" && probe.UserName == "me@hotmail.com"),
            Arg.Is<MailboxCredential>(credential => credential.IsAccessToken),
            Arg.Any<CancellationToken>());
        _store.Find(signIn.Id).ShouldBeNull();
        LogShowsNoToken();
    }

    [Test]
    public async Task Without_a_rotated_imap_token_the_issued_refresh_token_is_stored()
    {
        var account = await AddAsync();
        ImapRedemptionAnswers(MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(ImapAccessToken, null, TokenLifetimeSeconds)));

        await _completer.CompleteAsync(Hold(account.Id), GraphTokens());

        _protector.Unprotect(_repository.Read(account.Id).ProtectedSecret).ShouldBe(GraphRefreshToken);
    }

    [Test]
    public async Task A_sign_in_with_another_microsoft_account_changes_nothing()
    {
        var account = await AddAsync();
        MailServerAnswers(SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed));

        var outcome = await _completer.CompleteAsync(Hold(account.Id), GraphTokens());

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.MailboxRefusedLogin);
        AssertUnchanged(account.Id);
    }

    [TestCase(MicrosoftTokenRefreshKind.Rejected)]
    [TestCase(MicrosoftTokenRefreshKind.Failed)]
    [TestCase(MicrosoftTokenRefreshKind.ClientRejected)]
    public async Task A_refresh_token_that_gives_no_imap_token_keeps_the_old_secret(MicrosoftTokenRefreshKind kind)
    {
        var account = await AddAsync();
        ImapRedemptionAnswers(MicrosoftTokenRefreshResult.Of(kind));

        var outcome = await _completer.CompleteAsync(Hold(account.Id), GraphTokens());

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.OpenLinksNotVerified);
        AssertUnchanged(account.Id);
        await _tester.DidNotReceiveWithAnyArgs().TestAsync(default!, default!, default);
    }

    [TestCase(SourceConnectionTestKind.ServerUnreachable)]
    [TestCase(SourceConnectionTestKind.TlsFailed)]
    [TestCase(SourceConnectionTestKind.Failed)]
    public async Task An_unreachable_mail_server_keeps_the_old_secret(SourceConnectionTestKind kind)
    {
        var account = await AddAsync();
        MailServerAnswers(SourceConnectionTestResult.Failure(kind));

        (await _completer.CompleteAsync(Hold(account.Id), GraphTokens())).Result.ShouldBe(CompleteMicrosoftSignInResult.OpenLinksNotVerified);
        AssertUnchanged(account.Id);
    }

    [Test]
    public async Task The_secret_is_replaced_inside_the_account_lock_on_the_secret_read_there()
    {
        var account = await AddAsync();
        var probed = new TaskCompletionSource();
        _tester.TestAsync(Arg.Any<SourceAccount>(), Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            probed.TrySetResult();
            return SourceConnectionTestResult.Connected(MessageCount);
        });
        var lease = await _mailboxCache.LockAsync(account.Id, CancellationToken.None);

        var completing = _completer.CompleteAsync(Hold(account.Id), GraphTokens());
        await probed.Task;
        await Task.Delay(LockWaitMilliseconds);
        completing.IsCompleted.ShouldBeFalse();
        var current = _repository.Read(account.Id);
        await _repository.SaveRotatedSecretAsync(account.Id, current.ProtectedSecret, _protector.Protect("rotated-by-a-pass"), CancellationToken.None);
        lease.Dispose();

        (await completing).Result.ShouldBe(CompleteMicrosoftSignInResult.Completed);
        _protector.Unprotect(_repository.Read(account.Id).ProtectedSecret).ShouldBe(ImapRotatedRefreshToken);
        _repository.Calls.ShouldBe(["SaveRotatedSecret:True", "SaveOpenLinkSignIn:True"]);
    }

    [Test]
    public async Task A_deleted_account_is_unknown_and_microsoft_is_not_asked_again()
    {
        var outcome = await _completer.CompleteAsync(Hold(Guid.NewGuid()), GraphTokens());

        outcome.Result.ShouldBe(CompleteMicrosoftSignInResult.UnknownAccount);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    private async Task<SourceAccount> AddAsync()
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Hotmail",
            Host = "outlook.office365.com", Port = 993, UseSsl = true, UserName = "me@hotmail.com", Folder = "INBOX", IsEnabled = true,
            ProtectedSecret = _protector.Protect(OldRefreshToken), CreatedUtc = Now.UtcDateTime,
        };
        await _repository.AddAsync(account, CancellationToken.None);
        return account;
    }

    private PendingMicrosoftSignIn Hold(Guid accountId)
    {
        var signIn = new PendingMicrosoftSignIn
        {
            Id = Guid.NewGuid(), DeviceCode = "device-code-marker-6666", DisplayName = "Hotmail", MailboxAddress = "me@hotmail.com",
            AccountId = accountId, Purpose = MicrosoftSignInPurpose.OpenLinks, ExpiresUtc = Now.UtcDateTime.AddMinutes(15),
            IntervalSeconds = 5, NextPollUtc = Now.UtcDateTime,
        };
        _store.TryAdd(signIn, Now.UtcDateTime).ShouldBeTrue();
        return signIn;
    }

    private static MicrosoftTokens GraphTokens() => new(GraphAccessToken, GraphRefreshToken, TokenLifetimeSeconds);

    private void ImapRedemptionAnswers(MicrosoftTokenRefreshResult result) =>
        _tokenClient.RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(result);

    private void MailServerAnswers(SourceConnectionTestResult result) =>
        _tester.TestAsync(Arg.Any<SourceAccount>(), Arg.Any<MailboxCredential>(), Arg.Any<CancellationToken>()).Returns(result);

    private void AssertUnchanged(Guid accountId)
    {
        var stored = _repository.Read(accountId);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(OldRefreshToken);
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.NotSetUp);
        _graphCache.TryGet(accountId).ShouldBeNull();
        LogShowsNoToken();
    }

    private void LogShowsNoToken()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { OldRefreshToken, GraphRefreshToken, ImapRotatedRefreshToken, GraphAccessToken, ImapAccessToken })
        {
            logged.ShouldNotContain(secret);
        }
    }
}
