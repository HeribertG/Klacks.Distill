// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Ends an open-link sign-in. The pending sign-in is removed first. The refresh token Microsoft issued for <c>Mail.ReadBasic</c> is
/// redeemed once for the Outlook IMAP scope, and that IMAP token is tried once at the fixed Microsoft mail server for the account's
/// mailbox address (read-only, never the stored host): only a login the server accepts proves that the sign-in was made with this
/// mailbox's Microsoft account and that the new refresh token still serves the mailbox. A refused login ends as
/// <see cref="CompleteMicrosoftSignInResult.MailboxRefusedLogin"/>; no IMAP token or a server that cannot be checked ends as
/// <see cref="CompleteMicrosoftSignInResult.OpenLinksNotVerified"/>; in both cases nothing is stored and the old refresh token stays.
/// When proven, the newest refresh token (the one the IMAP redemption rotated, else the issued one) is encrypted and stored inside the
/// account's refresh lock, conditionally on the secret read inside that lock, together with the enabled state; the Graph access token
/// of the sign-in is cached with the newly stored secret as its source, the IMAP token is not kept. Log lines carry the result kind
/// and the account id only.
/// </summary>
/// <param name="repository">Reads the account and stores the proven sign-in</param>
/// <param name="tokenClient">Redeems the new refresh token for the IMAP scope</param>
/// <param name="pendingSignIns">Forgets the ended sign-in</param>
/// <param name="protector">Encrypts the refresh token</param>
/// <param name="accountLocks">The mailbox token cache, used for its per-account refresh lock</param>
/// <param name="graphTokens">Receives the Graph access token</param>
/// <param name="mailboxTester">Tries the IMAP token at the Microsoft mail server</param>
/// <param name="logger">Logs the end by result kind and account id</param>
public sealed class OpenLinkConsentCompleter(
    ISourceAccountRepository repository,
    IMicrosoftTokenClient tokenClient,
    IPendingSignInStore pendingSignIns,
    ISecretProtector protector,
    IMicrosoftAccessTokenCache accountLocks,
    IMicrosoftGraphTokenCache graphTokens,
    ISourceConnectionTester mailboxTester,
    ILogger<OpenLinkConsentCompleter> logger) : IOpenLinkConsentCompleter
{
    public async Task<CompleteMicrosoftSignInOutcome> CompleteAsync(PendingMicrosoftSignIn signIn, MicrosoftTokens tokens)
    {
        pendingSignIns.Remove(signIn.Id);
        if (signIn.AccountId is not { } accountId || string.IsNullOrEmpty(tokens.RefreshToken))
        {
            return End(CompleteMicrosoftSignInResult.Failed, signIn.AccountId);
        }

        var account = await repository.FindAsync(accountId, CancellationToken.None);
        if (account is null || !SourceAccountKinds.IsMicrosoftMailbox(account))
        {
            return End(CompleteMicrosoftSignInResult.UnknownAccount, accountId);
        }

        var imap = await tokenClient.RefreshAsync(tokens.RefreshToken, CancellationToken.None);
        if (imap.Kind != MicrosoftTokenRefreshKind.Refreshed || imap.Tokens is not { } imapTokens)
        {
            return End(CompleteMicrosoftSignInResult.OpenLinksNotVerified, accountId);
        }

        var probe = await mailboxTester.TestAsync(
            ProbeAccount(accountId, account.UserName), MailboxCredential.AccessToken(imapTokens.AccessToken), CancellationToken.None);
        if (probe.Kind == SourceConnectionTestKind.AuthenticationFailed)
        {
            return End(CompleteMicrosoftSignInResult.MailboxRefusedLogin, accountId);
        }

        if (probe.Kind is not (SourceConnectionTestKind.Connected or SourceConnectionTestKind.FolderNotFound))
        {
            return End(CompleteMicrosoftSignInResult.OpenLinksNotVerified, accountId);
        }

        var newest = string.IsNullOrEmpty(imapTokens.RefreshToken) ? tokens.RefreshToken : imapTokens.RefreshToken;
        var protectedSecret = protector.Protect(newest);
        using (await accountLocks.LockAsync(accountId, CancellationToken.None))
        {
            var current = await repository.FindAsync(accountId, CancellationToken.None);
            if (current is null
                || !await repository.SaveOpenLinkSignInAsync(accountId, current.ProtectedSecret, protectedSecret, CancellationToken.None))
            {
                return End(CompleteMicrosoftSignInResult.UnknownAccount, accountId);
            }

            graphTokens.Store(accountId, tokens.AccessToken, tokens.ExpiresInSeconds, protectedSecret);
        }

        logger.LogInformation("Open links in Outlook set up for source account {AccountId}", accountId);
        return new CompleteMicrosoftSignInOutcome(
            CompleteMicrosoftSignInResult.Completed, accountId, Renewed: true, MailboxVerified: true, OpenLinksEnabled: true);
    }

    private static SourceAccount ProbeAccount(Guid accountId, string mailboxAddress) => new()
    {
        Id = accountId,
        Kind = SourceKind.Imap,
        AuthKind = SourceAuthKind.MicrosoftOAuth,
        Host = MicrosoftMailboxDefaults.ImapHost,
        Port = MicrosoftMailboxDefaults.ImapPort,
        UseSsl = true,
        UserName = mailboxAddress,
        Folder = MicrosoftMailboxDefaults.Folder,
        IsEnabled = true,
    };

    private CompleteMicrosoftSignInOutcome End(CompleteMicrosoftSignInResult result, Guid? accountId)
    {
        logger.LogWarning("Open-link sign-in for source account {AccountId} ended: {Result}", accountId, result);
        return new CompleteMicrosoftSignInOutcome(result, null);
    }
}
