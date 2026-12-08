// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Turns the stored secret of an account into the credential for the IMAP login. A password account gets its decrypted password. A
/// Microsoft account gets its cached access token while it is valid; otherwise the resolver takes the account's refresh lock, checks
/// the cache again, re-reads the account (so a refresh token rotated by another caller is the one used) and refreshes. A rotated
/// refresh token is stored before the access token is cached or returned; if storing fails, the access token is not used at all. Both
/// writes are conditional on the stored secret the refresh used: when a new sign-in replaced it meanwhile (or the account is gone),
/// nothing is written, nothing is cached and the call reports a transient failure, so the next pass starts from the new secret.
/// When Microsoft rejects the refresh token, the cached token is dropped and the account is marked as needing a new sign-in; it is
/// not refreshed again until then. When Microsoft rejects the application id itself, the account reports that and keeps its sign-in:
/// nothing is marked, and the next call refreshes again. A refresh token that can no longer be decrypted (lost key ring) also asks for a new sign-in, but
/// without setting the flag, because Microsoft did not reject anything. An account deleted meanwhile is reported as unreadable. Log
/// lines carry the account id only.
/// A Slack account gets its decrypted user token (no cache, no refresh, no Microsoft configuration needed); while it needs a new token,
/// or when the token can no longer be decrypted, it is not read (the flag is not set for an undecryptable token). A Telegram account is
/// resolved like a Slack account: its decrypted stored secret (the JSON with the api_hash and the session) is the credential. The pair of kind and
/// sign-in kind is checked first against <see cref="SourceAccountKinds"/>: any pair that is not known, including values no enum member
/// has, is unreadable before anything is decrypted, so a Slack token never reaches a mail login and no stored secret of such a row
/// reaches Microsoft. The Microsoft path is taken only for a mailbox with a Microsoft sign-in. A Hacker News account holds no secret
/// (<see cref="SourceAccountKinds.HoldsNoSecret"/>): it gets the empty credential before the sign-in flag is looked at and before
/// anything is decrypted, because no route could ever clear that flag for it.
/// </summary>
/// <param name="accounts">Re-reads the account, stores a rotated refresh token and the "needs new sign-in" flag</param>
/// <param name="protector">Decrypts the stored secret and encrypts a rotated refresh token</param>
/// <param name="tokenClient">Refreshes the access token at Microsoft</param>
/// <param name="tokenCache">Holds access tokens in memory and serialises refreshing per account</param>
/// <param name="options">Whether the Microsoft sign-in is configured</param>
/// <param name="logger">Logs an undecryptable secret and a lost sign-in by account id</param>
public sealed class MailboxCredentialResolver(
    ISourceAccountRepository accounts,
    ISecretProtector protector,
    IMicrosoftTokenClient tokenClient,
    IMicrosoftAccessTokenCache tokenCache,
    IOptions<MicrosoftSignInOptions> options,
    ILogger<MailboxCredentialResolver> logger) : IMailboxCredentialResolver
{
    public async Task<MailboxCredentialResolution> ResolveAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsValidPair(account.Kind, account.AuthKind))
        {
            logger.LogWarning("Source account {AccountId} has a kind that does not fit its sign-in; it is not read", account.Id);
            return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.Unreadable);
        }

        if (SourceAccountKinds.IsChat(account))
        {
            return ResolveChat(account);
        }

        if (SourceAccountKinds.IsPasswordMailbox(account))
        {
            return TryUnprotect(account, out var password)
                ? MailboxCredentialResolution.Resolved(MailboxCredential.Password(password))
                : MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.Unreadable);
        }

        if (!SourceAccountKinds.IsMicrosoftMailbox(account))
        {
            return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.Unreadable);
        }

        if (account.NeedsSignIn)
        {
            tokenCache.Forget(account.Id);
            return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired);
        }

        if (!options.Value.IsConfigured)
        {
            return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInNotConfigured);
        }

        if (tokenCache.TryGet(account.Id) is { } cached)
        {
            return MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(cached));
        }

        using (await tokenCache.LockAsync(account.Id, cancellationToken))
        {
            if (tokenCache.TryGet(account.Id) is { } refreshedMeanwhile)
            {
                return MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(refreshedMeanwhile));
            }

            var current = await accounts.FindAsync(account.Id, cancellationToken);
            if (current is null)
            {
                tokenCache.Forget(account.Id);
                return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.Unreadable);
            }

            if (current.NeedsSignIn)
            {
                tokenCache.Forget(account.Id);
                return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired);
            }

            if (!TryUnprotect(current, out var refreshToken))
            {
                tokenCache.Forget(account.Id);
                return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired);
            }

            return await RefreshAsync(current.Id, current.ProtectedSecret, refreshToken, cancellationToken);
        }
    }

    public void DiscardRejectedAccessToken(Guid accountId) => tokenCache.Forget(accountId);

    private MailboxCredentialResolution ResolveChat(SourceAccount account)
    {
        if (SourceAccountKinds.HoldsNoSecret(account))
        {
            return MailboxCredentialResolution.Resolved(MailboxCredential.None());
        }

        if (account.NeedsSignIn)
        {
            return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired);
        }

        return TryUnprotect(account, out var userToken)
            ? MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(userToken))
            : MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired);
    }

    private async Task<MailboxCredentialResolution> RefreshAsync(
        Guid accountId, string usedProtectedSecret, string refreshToken, CancellationToken cancellationToken)
    {
        var refreshed = await tokenClient.RefreshAsync(refreshToken, cancellationToken);
        if (refreshed.Kind == MicrosoftTokenRefreshKind.Rejected)
        {
            tokenCache.Forget(accountId);
            if (!await accounts.MarkNeedsSignInAsync(accountId, usedProtectedSecret, cancellationToken))
            {
                return Superseded(accountId);
            }

            logger.LogWarning("Source account {AccountId} needs a new Microsoft sign-in", accountId);
            return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInRequired);
        }

        if (refreshed.Kind == MicrosoftTokenRefreshKind.ClientRejected)
        {
            logger.LogWarning("Microsoft rejected the application id at the refresh of source account {AccountId}", accountId);
            return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInAppRejected);
        }

        if (refreshed.Kind != MicrosoftTokenRefreshKind.Refreshed || refreshed.Tokens is not { } tokens)
        {
            logger.LogWarning("The Microsoft sign-in service could not refresh source account {AccountId}", accountId);
            return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInServiceUnreachable);
        }

        if (!string.IsNullOrEmpty(tokens.RefreshToken) && !string.Equals(tokens.RefreshToken, refreshToken, StringComparison.Ordinal))
        {
            var stored = await accounts.SaveRotatedSecretAsync(
                accountId, usedProtectedSecret, protector.Protect(tokens.RefreshToken), CancellationToken.None);
            if (!stored)
            {
                return Superseded(accountId);
            }
        }

        tokenCache.Store(accountId, tokens.AccessToken, tokens.ExpiresInSeconds);
        return MailboxCredentialResolution.Resolved(MailboxCredential.AccessToken(tokens.AccessToken));
    }

    private MailboxCredentialResolution Superseded(Guid accountId)
    {
        logger.LogWarning("The stored secret of source account {AccountId} changed during the refresh; the result was discarded", accountId);
        return MailboxCredentialResolution.Unresolved(MailboxCredentialStatus.SignInServiceUnreachable);
    }

    private bool TryUnprotect(SourceAccount account, [NotNullWhen(true)] out string? secret)
    {
        try
        {
            secret = protector.Unprotect(account.ProtectedSecret);
            return true;
        }
        catch (CryptographicException)
        {
            logger.LogWarning("The stored secret of source account {AccountId} cannot be decrypted", account.Id);
            secret = null;
            return false;
        }
    }
}
