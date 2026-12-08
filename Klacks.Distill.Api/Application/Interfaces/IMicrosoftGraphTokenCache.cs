// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Microsoft Graph access tokens of the open links, in memory only, one per account, apart from the mailbox tokens so a Graph token
/// never reaches the IMAP login. Each token is kept together with the stored (encrypted) secret that was in the database when it was
/// issued, and both are given out together. Refreshing is serialised by the mailbox cache's lock
/// (<see cref="IMicrosoftAccessTokenCache.LockAsync"/>), because both come from the same refresh token. Same lifetime rule: a token is
/// given out until <see cref="MicrosoftMailboxDefaults.AccessTokenSafetyMarginMinutes"/> minutes before its expiry.
/// </summary>
public interface IMicrosoftGraphTokenCache
{
    /// <returns>A resolved token with the secret it came from, or null when none is usable</returns>
    GraphTokenResolution? TryGet(Guid accountId);

    /// <param name="accountId">The account</param>
    /// <param name="accessToken">The Graph access token</param>
    /// <param name="expiresInSeconds">Its lifetime; without one nothing is stored</param>
    /// <param name="usedProtectedSecret">The stored secret as it is in the database after the refresh that issued the token</param>
    void Store(Guid accountId, string accessToken, int? expiresInSeconds, string usedProtectedSecret);

    void Forget(Guid accountId);

    /// <summary>
    /// Drops the tokens of all accounts: the application id they were issued for no longer applies.
    /// </summary>
    void Clear();
}
