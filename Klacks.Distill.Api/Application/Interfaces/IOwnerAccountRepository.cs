// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the single owner row.
/// </summary>
public interface IOwnerAccountRepository
{
    Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the owner row. Returns false, and writes nothing, when an owner exists already (also when another insert won a race).
    /// </summary>
    Task<bool> TryAddAsync(OwnerAccount owner, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the owner row together with its first recovery codes and, when the setup chose it, its first passkey (the setup of the
    /// internet mode, which sets up the second factor in the same step), in one transaction. Returns false, and writes nothing, when an
    /// owner exists already.
    /// </summary>
    /// <param name="owner">The owner row, with its confirmed authenticator when the setup chose the app</param>
    /// <param name="recoveryCodes">The first recovery codes (hashes only)</param>
    /// <param name="firstPasskey">The first passkey when the setup chose it; null otherwise</param>
    Task<bool> TryAddAsync(
        OwnerAccount owner, IReadOnlyList<OwnerRecoveryCode> recoveryCodes, OwnerPasskey? firstPasskey, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a new password hash and, in the same transaction, revokes every session but <paramref name="keptSessionId"/>. Returns false,
    /// and writes nothing, when no owner exists.
    /// </summary>
    /// <param name="passwordHash">The hash of the new password</param>
    /// <param name="changedUtc">The time of the change, also the revocation time of the other sessions</param>
    /// <param name="keptSessionId">The session that made the change and stays signed in</param>
    Task<bool> SavePasswordAsync(string passwordHash, DateTime changedUtc, Guid keptSessionId, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the hash (re-hash of the same password with current parameters), and only while the stored hash is still the
    /// one that was verified; the change time and the sessions stay.
    /// </summary>
    /// <param name="verifiedPasswordHash">The stored hash the password was checked against</param>
    /// <param name="passwordHash">The new hash of the same password</param>
    /// <returns>False when no owner exists or the hash changed meanwhile (a password change or reset won); nothing is written
    /// then</returns>
    Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash, CancellationToken cancellationToken);
}
