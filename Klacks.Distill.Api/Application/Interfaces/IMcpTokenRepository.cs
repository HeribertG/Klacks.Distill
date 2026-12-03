// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the MCP access tokens. A token is found by the hash of its string and is never deleted in this delivery,
/// only revoked.
/// </summary>
public interface IMcpTokenRepository
{
    /// <summary>
    /// Adds the token when fewer than <paramref name="maxActive"/> tokens are active at <paramref name="nowUtc"/>; the count and the
    /// insert are one atomic step, so creations at the same moment cannot pass the limit together. False when the limit is reached.
    /// </summary>
    /// <param name="token">The new token</param>
    /// <param name="maxActive">How many tokens may be active</param>
    /// <param name="nowUtc">The moment the active tokens are counted at</param>
    Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>The token with this hash that is active at <paramref name="nowUtc"/> (<see cref="McpAccessToken.ActiveAt"/>), or null.</summary>
    /// <param name="tokenHash">Lower-case hex SHA-256 of the token string</param>
    /// <param name="nowUtc">The moment the expiry is checked against</param>
    Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="usedUtc"/> as the last use of the token, but only when it was never used or last used before
    /// <paramref name="touchedBeforeUtc"/>, so a burst of calls writes the row at most once per interval.
    /// </summary>
    /// <param name="id">The token id</param>
    /// <param name="usedUtc">The time of this use</param>
    /// <param name="touchedBeforeUtc">A stored last use at or after this time is left as it is</param>
    Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken);

    /// <summary>Every token, newest first, revoked and expired ones included.</summary>
    Task<IReadOnlyList<McpAccessToken>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Revokes the token; true when it exists (also when it was revoked before, the first revocation time stays), false when it does not.</summary>
    /// <param name="id">The token id</param>
    /// <param name="revokedUtc">The time of the revocation</param>
    Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken);
}
