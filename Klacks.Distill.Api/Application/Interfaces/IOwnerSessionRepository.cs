// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the server-side owner sessions. A session is found by the hash of the id in its cookie; ending a session
/// writes its revocation time, and only the sweep deletes rows.
/// </summary>
public interface IOwnerSessionRepository
{
    /// <summary>
    /// Adds the session in one transaction that locks the owner row: only while the stored password hash is still
    /// <paramref name="verifiedPasswordHash"/> (a password change that committed meanwhile wins and nothing is added), and when
    /// <paramref name="maxActive"/> sessions would be exceeded, the longest unused ones are revoked first (a restricted session only
    /// ever revokes restricted ones). The session the sign-in replaces
    /// (the still valid cookie of the same browser) is revoked in the same transaction before the count, so a sign-in again from the same
    /// browser never takes a second slot.
    /// </summary>
    /// <param name="session">The new session; its creation time is the moment the active sessions are counted at</param>
    /// <param name="verifiedPasswordHash">The stored hash the password of this sign-in was checked against</param>
    /// <param name="maxActive">How many sessions may be active together, the new one included</param>
    /// <param name="replacedSessionId">The session of the cookie this sign-in came with; null when it came without a valid one</param>
    /// <returns>False when no owner exists, the password hash changed meanwhile, or a session restricted to the recovery way finds no
    /// restricted session to push out of a full list; then nothing is revoked either</returns>
    Task<bool> AddAsync(
        OwnerSession session, string verifiedPasswordHash, int maxActive, Guid? replacedSessionId, CancellationToken cancellationToken);

    /// <summary>The session with this hash that is active at <paramref name="nowUtc"/> (<see cref="OwnerSession.ActiveAt"/>), or
    /// null.</summary>
    /// <param name="tokenHash">Lower-case hex SHA-256 of the session id in the cookie</param>
    /// <param name="nowUtc">The moment the expiry is checked against</param>
    Task<OwnerSession?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the last use and the new idle end of an unrevoked session, but only when it was last seen before
    /// <paramref name="seenBeforeUtc"/>, so a burst of requests writes the row at most once per interval.
    /// </summary>
    /// <param name="id">The session</param>
    /// <param name="seenUtc">The moment of the request</param>
    /// <param name="idleExpiresUtc">The new end of the idle time</param>
    /// <param name="seenBeforeUtc">Only an older last use is overwritten</param>
    Task TouchAsync(Guid id, DateTime seenUtc, DateTime idleExpiresUtc, DateTime seenBeforeUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Renews the freshness of one session that is active at <paramref name="authenticatedUtc"/> after a step-up: only
    /// <c>authenticated_utc</c> changes (and, for a passkey step-up, <c>passkey_verified_utc</c>), never the id, the token hash or any end
    /// (login design §4.3).
    /// </summary>
    /// <param name="id">The session</param>
    /// <param name="authenticatedUtc">The moment of the step-up</param>
    /// <param name="byPasskey">True when a passkey proved the step-up</param>
    /// <returns>False when no such active session exists</returns>
    Task<bool> RenewAuthenticationAsync(Guid id, DateTime authenticatedUtc, bool byPasskey, CancellationToken cancellationToken);

    /// <summary>The sessions active at <paramref name="nowUtc"/>, the most recently used first.</summary>
    /// <param name="nowUtc">The moment the expiry is checked against</param>
    Task<IReadOnlyList<OwnerSession>> ListActiveAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Revokes one session that is active at <paramref name="revokedUtc"/>.</summary>
    /// <returns>False when no such active session exists</returns>
    Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Revokes every session that is not revoked yet.</summary>
    /// <returns>The number of sessions revoked</returns>
    Task<int> RevokeAllAsync(DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Deletes every session that was revoked, or ran out of idle or absolute time, before <paramref name="cutoffUtc"/>.</summary>
    /// <returns>The number of rows deleted</returns>
    Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
