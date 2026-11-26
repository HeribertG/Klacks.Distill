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
    /// Stores a new password hash with a new security stamp. Returns false when no owner exists.
    /// </summary>
    Task<bool> SavePasswordAsync(string passwordHash, string securityStamp, DateTime changedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the hash (re-hash of the same password with current parameters), and only while the stored hash is still the
    /// one that was verified; the stamp and the change time stay.
    /// </summary>
    /// <param name="verifiedPasswordHash">The stored hash the password was checked against</param>
    /// <param name="passwordHash">The new hash of the same password</param>
    /// <returns>False when no owner exists or the hash changed meanwhile (a password change or reset won); nothing is written then</returns>
    Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the security stamp, which ends every session issued with the old one. The hash and the change time stay.
    /// </summary>
    /// <returns>False when no owner exists</returns>
    Task<bool> SaveSecurityStampAsync(string securityStamp, CancellationToken cancellationToken);
}
