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
/// Turns the stored refresh token of a Microsoft mailbox into a Graph access token for <c>Mail.ReadBasic</c>, only while the mailbox
/// does not need a new sign-in and its open links are enabled. It works like <see cref="MailboxCredentialResolver"/>: the cached
/// Graph token while it is valid; otherwise the account's refresh lock (the same lock the mailbox uses, because both resources come
/// from one refresh token), a second look at the cache, a fresh read of the account, a refresh with the Graph scope, a rotated
/// refresh token stored conditionally on the secret the refresh used before the Graph token is cached or returned. A rejected Graph
/// refresh marks only the open links for renewal (conditionally) and never the mailbox. Log lines carry the account id only.
/// </summary>
/// <param name="accounts">Re-reads the account, stores a rotated refresh token and the renewal mark</param>
/// <param name="protector">Decrypts the stored secret and encrypts a rotated refresh token</param>
/// <param name="tokenClient">Refreshes with the Graph scope</param>
/// <param name="accountLocks">The mailbox token cache, used only for its per-account refresh lock</param>
/// <param name="graphTokens">Holds the Graph access tokens</param>
/// <param name="options">Whether the Microsoft sign-in is configured</param>
/// <param name="logger">Logs by account id</param>
public sealed class MicrosoftGraphTokenResolver(
    ISourceAccountRepository accounts,
    ISecretProtector protector,
    IMicrosoftTokenClient tokenClient,
    IMicrosoftAccessTokenCache accountLocks,
    IMicrosoftGraphTokenCache graphTokens,
    IOptions<MicrosoftSignInOptions> options,
    ILogger<MicrosoftGraphTokenResolver> logger) : IMicrosoftGraphTokenResolver
{
    public async Task<GraphTokenResolution> ResolveAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsMicrosoftMailbox(account))
        {
            return GraphTokenResolution.Unresolved(GraphTokenStatus.Unavailable);
        }

        if (StatusOf(account) is { } blocked)
        {
            return GraphTokenResolution.Unresolved(blocked);
        }

        if (!options.Value.IsConfigured)
        {
            return GraphTokenResolution.Unresolved(GraphTokenStatus.NotConfigured);
        }

        if (graphTokens.TryGet(account.Id) is { } cached)
        {
            return GraphTokenResolution.Resolved(cached);
        }

        using (await accountLocks.LockAsync(account.Id, cancellationToken))
        {
            if (graphTokens.TryGet(account.Id) is { } refreshedMeanwhile)
            {
                return GraphTokenResolution.Resolved(refreshedMeanwhile);
            }

            var current = await accounts.FindAsync(account.Id, cancellationToken);
            if (current is null)
            {
                graphTokens.Forget(account.Id);
                return GraphTokenResolution.Unresolved(GraphTokenStatus.Unavailable);
            }

            if (StatusOf(current) is { } blockedNow)
            {
                graphTokens.Forget(account.Id);
                return GraphTokenResolution.Unresolved(blockedNow);
            }

            if (!TryUnprotect(current, out var refreshToken))
            {
                return GraphTokenResolution.Unresolved(GraphTokenStatus.SignInRequired);
            }

            return await RefreshAsync(current.Id, current.ProtectedSecret, refreshToken, cancellationToken);
        }
    }

    public void Discard(Guid accountId) => graphTokens.Forget(accountId);

    public async Task MarkNeedsRenewalAsync(Guid accountId, CancellationToken cancellationToken)
    {
        using (await accountLocks.LockAsync(accountId, cancellationToken))
        {
            graphTokens.Forget(accountId);
            var current = await accounts.FindAsync(accountId, cancellationToken);
            if (current is not null && await accounts.MarkOpenLinksNeedRenewalAsync(accountId, current.ProtectedSecret, CancellationToken.None))
            {
                logger.LogWarning("The open links of source account {AccountId} need a new setup", accountId);
            }
        }
    }

    private static GraphTokenStatus? StatusOf(SourceAccount account)
    {
        if (account.NeedsSignIn)
        {
            return GraphTokenStatus.SignInRequired;
        }

        return account.MailOpenLinkState == MailOpenLinkState.Enabled ? null : GraphTokenStatus.NeedsRenewal;
    }

    private async Task<GraphTokenResolution> RefreshAsync(
        Guid accountId, string usedProtectedSecret, string refreshToken, CancellationToken cancellationToken)
    {
        var refreshed = await tokenClient.RefreshForGraphAsync(refreshToken, cancellationToken);
        if (refreshed.Kind == MicrosoftTokenRefreshKind.Rejected)
        {
            graphTokens.Forget(accountId);
            if (!await accounts.MarkOpenLinksNeedRenewalAsync(accountId, usedProtectedSecret, CancellationToken.None))
            {
                return Superseded(accountId);
            }

            logger.LogWarning("The open links of source account {AccountId} need a new setup", accountId);
            return GraphTokenResolution.Unresolved(GraphTokenStatus.NeedsRenewal);
        }

        if (refreshed.Kind != MicrosoftTokenRefreshKind.Refreshed || refreshed.Tokens is not { } tokens)
        {
            logger.LogWarning("The Microsoft sign-in service could not give a Graph token for source account {AccountId}", accountId);
            return GraphTokenResolution.Unresolved(GraphTokenStatus.Unavailable);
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

        graphTokens.Store(accountId, tokens.AccessToken, tokens.ExpiresInSeconds);
        return GraphTokenResolution.Resolved(tokens.AccessToken);
    }

    private GraphTokenResolution Superseded(Guid accountId)
    {
        logger.LogWarning("The stored secret of source account {AccountId} changed during the Graph refresh; the result was discarded", accountId);
        return GraphTokenResolution.Unresolved(GraphTokenStatus.Unavailable);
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
