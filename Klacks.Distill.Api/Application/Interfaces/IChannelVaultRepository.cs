// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the channel vault: the single vault row with its wrapped key and its one waiting pairing code, and the
/// encrypted entries. The server never reads the key material or the ciphertext.
/// </summary>
public interface IChannelVaultRepository
{
    /// <summary>The vault row, or null when no browser has used the vault yet.</summary>
    Task<ChannelVault?> FindAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The vault row; created with a fresh vault id when it does not exist. Two first uses at the same moment end with one row and the
    /// same id for both.
    /// </summary>
    /// <param name="nowUtc">The creation time of a new row</param>
    Task<ChannelVault> EnsureAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Stores the one waiting pairing code; a new code replaces the old one and the wrong-attempt count starts again.</summary>
    /// <param name="codeHash">The keyed hash of the normalised code (lower-case hex HMAC-SHA256)</param>
    /// <param name="expiresUtc">When the code stops working</param>
    /// <param name="nowUtc">The time of the change</param>
    Task SetPairingCodeAsync(string codeHash, DateTime expiresUtc, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Uses the waiting code once, by a conditional update: true only when the hash matches, the code has not expired and fewer than the
    /// allowed wrong attempts were made. Every attempt while a code waits is counted before it is compared, and only a counted attempt is
    /// compared (in constant time), so attempts at the same moment never get more comparisons than allowed; the fifth wrong one, or an
    /// expiry, burns the code.
    /// </summary>
    /// <param name="codeHash">The keyed hash of the code the caller sent (lower-case hex HMAC-SHA256)</param>
    /// <param name="nowUtc">The moment the expiry is checked against</param>
    Task<bool> ConsumePairingCodeAsync(string codeHash, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the wrapped vault key over the expected key version, by a conditional update, and raises the key version by exactly one.
    /// False when the stored key version differs.
    /// </summary>
    /// <param name="expectedKeyVersion">The key version the caller saw</param>
    /// <param name="iterations">The key-derivation iterations</param>
    /// <param name="salt">The key-derivation salt</param>
    /// <param name="wrapIv">The nonce of the key wrap</param>
    /// <param name="wrappedKey">The wrapped vault key</param>
    /// <param name="nowUtc">The time of the change</param>
    Task<bool> SetKeyAsync(
        int expectedKeyVersion, int iterations, byte[] salt, byte[] wrapIv, byte[] wrappedKey, DateTime nowUtc,
        CancellationToken cancellationToken);

    /// <summary>Every entry, oldest first, reserved ones included.</summary>
    Task<IReadOnlyList<VaultEntry>> ListEntriesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Adds a reserved entry (version 0, no ciphertext) when fewer than <paramref name="maxEntries"/> exist and no entry has its service
    /// key; the count, the key check and the insert are one atomic step under a table lock.
    /// </summary>
    /// <param name="entry">The reserved entry</param>
    /// <param name="maxEntries">How many entries a vault may hold</param>
    Task<ReserveVaultEntryResult> ReserveEntryAsync(VaultEntry entry, int maxEntries, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the ciphertext of an entry as its next version, by a conditional update: only when the stored version is
    /// <paramref name="version"/> minus one. A known entry with another version is a conflict, an unknown id is not found.
    /// </summary>
    /// <param name="id">The entry id</param>
    /// <param name="version">The new version</param>
    /// <param name="iv">The nonce of the ciphertext</param>
    /// <param name="ciphertext">The ciphertext</param>
    /// <param name="nowUtc">The time of the change</param>
    Task<StoreVaultEntryResult> StoreEntryAsync(
        Guid id, int version, byte[] iv, byte[] ciphertext, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Deletes the entry; false when it does not exist.</summary>
    /// <param name="id">The entry id</param>
    Task<bool> DeleteEntryAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Deletes every entry and the vault row in one transaction; the next use creates a new vault with a new vault id.</summary>
    Task ResetAsync(CancellationToken cancellationToken);
}
