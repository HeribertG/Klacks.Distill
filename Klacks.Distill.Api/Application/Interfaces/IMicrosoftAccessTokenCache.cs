// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Microsoft access tokens held in memory only (never stored, never logged), one per source account, and one lock per account
/// that serialises refreshing. Process-wide: the pass and every API request share it. Bounded by the number of accounts: a token
/// exists only for an account that resolved one, and a lock only while somebody holds or waits for it.
/// </summary>
public interface IMicrosoftAccessTokenCache
{
    /// <returns>The access token while it is more than <see cref="MicrosoftMailboxDefaults.AccessTokenSafetyMarginMinutes"/>
    /// minutes away from its expiry; otherwise null (a stale token is dropped)</returns>
    string? TryGet(Guid accountId);

    /// <summary>
    /// Keeps the token until the safety margin before its expiry. A token without a lifetime, or one that is already inside the
    /// margin, is not kept.
    /// </summary>
    void Store(Guid accountId, string accessToken, int? expiresInSeconds);

    /// <summary>
    /// Drops the token of the account: deleted, signed in again, marked as needing a new sign-in, or rejected by the mail server.
    /// The lock is not affected.
    /// </summary>
    void Forget(Guid accountId);

    /// <summary>
    /// Drops the tokens of all accounts: the application id they were issued for no longer applies. The locks are not affected.
    /// </summary>
    void Clear();

    /// <summary>
    /// Waits until no other caller holds the lock of this account and returns a lease that releases it when disposed (disposing
    /// twice is harmless). Different accounts never wait for each other. A cancelled wait throws and leaves nothing behind.
    /// </summary>
    Task<IDisposable> LockAsync(Guid accountId, CancellationToken cancellationToken);
}
