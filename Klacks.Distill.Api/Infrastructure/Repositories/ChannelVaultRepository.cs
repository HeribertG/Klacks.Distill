// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the channel vault: the single vault row (created on first use with a fresh vault id; two first uses at once end with one
/// row), the one pairing code (used at most once by a conditional update; every attempt is counted first, by a conditional update
/// that passes only while fewer than the allowed attempts were counted, and only a counted attempt is compared, in constant time and
/// outside the database, so attempts at the same moment never get more comparisons than allowed; a right code is then used by a
/// conditional update on the value that was compared, which also clears the count; the fifth wrong attempt or an expiry burns the
/// code), the wrapped key (written
/// only over the expected key version), and the entries (a reservation counts and inserts under a table lock so the limit and the
/// one-entry-per-key rule hold under concurrency; a stored entry moves only to the next version). A reset deletes the entries and the
/// row in one transaction, so the next use starts a new vault with a new id.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class ChannelVaultRepository(DistillDbContext context) : IChannelVaultRepository
{
    public Task<ChannelVault?> FindAsync(CancellationToken cancellationToken) =>
        context.ChannelVaults.AsNoTracking().SingleOrDefaultAsync(vault => vault.Id == SingleRowIds.ChannelVault, cancellationToken);

    public async Task<ChannelVault> EnsureAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var existing = await FindAsync(cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var created = new ChannelVault { Id = SingleRowIds.ChannelVault, VaultId = Guid.NewGuid(), CreatedUtc = nowUtc, UpdatedUtc = nowUtc };
        var entry = context.ChannelVaults.Add(created);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            entry.State = EntityState.Detached;
            return created;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            return (await FindAsync(cancellationToken))!;
        }
    }

    public async Task SetPairingCodeAsync(string codeHash, DateTime expiresUtc, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await EnsureAsync(nowUtc, cancellationToken);
        await context.ChannelVaults
            .Where(vault => vault.Id == SingleRowIds.ChannelVault)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(vault => vault.PairingCodeHash, codeHash)
                    .SetProperty(vault => vault.PairingCodeExpiresUtc, expiresUtc)
                    .SetProperty(vault => vault.PairingCodeFailures, 0)
                    .SetProperty(vault => vault.UpdatedUtc, nowUtc),
                cancellationToken);
    }

    public async Task<bool> ConsumePairingCodeAsync(string codeHash, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var counted = await context.ChannelVaults
            .Where(vault => vault.Id == SingleRowIds.ChannelVault && vault.PairingCodeHash != null
                && vault.PairingCodeFailures < VaultDefaults.MaxPairingFailures)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(vault => vault.PairingCodeFailures, vault => vault.PairingCodeFailures + 1),
                cancellationToken);
        if (counted == 1 && await ReadWaitingCodeIfEqualAsync(codeHash, cancellationToken) is { } stored
            && await ClearCodeAsync(
                vault => vault.PairingCodeHash == stored && vault.PairingCodeExpiresUtc > nowUtc, cancellationToken) == 1)
        {
            return true;
        }

        await ClearCodeAsync(
            vault => vault.PairingCodeHash != null
                && (vault.PairingCodeFailures >= VaultDefaults.MaxPairingFailures || vault.PairingCodeExpiresUtc <= nowUtc),
            cancellationToken);
        return false;
    }

    private async Task<string?> ReadWaitingCodeIfEqualAsync(string codeHash, CancellationToken cancellationToken)
    {
        var stored = await context.ChannelVaults
            .Where(vault => vault.Id == SingleRowIds.ChannelVault)
            .Select(vault => vault.PairingCodeHash)
            .SingleOrDefaultAsync(cancellationToken);
        return stored is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(codeHash))
            ? stored
            : null;
    }

    public async Task<bool> SetKeyAsync(
        int expectedKeyVersion, int iterations, byte[] salt, byte[] wrapIv, byte[] wrappedKey, DateTime nowUtc,
        CancellationToken cancellationToken) =>
        await context.ChannelVaults
            .Where(vault => vault.Id == SingleRowIds.ChannelVault && vault.KeyVersion == expectedKeyVersion)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(vault => vault.KdfIterations, iterations)
                    .SetProperty(vault => vault.KdfSalt, salt)
                    .SetProperty(vault => vault.WrapIv, wrapIv)
                    .SetProperty(vault => vault.WrappedKey, wrappedKey)
                    .SetProperty(vault => vault.KeyVersion, expectedKeyVersion + 1)
                    .SetProperty(vault => vault.UpdatedUtc, nowUtc),
                cancellationToken) == 1;

    public async Task<IReadOnlyList<VaultEntry>> ListEntriesAsync(CancellationToken cancellationToken) =>
        await context.VaultEntries.AsNoTracking().OrderBy(entry => entry.CreatedUtc).ThenBy(entry => entry.Id).ToListAsync(cancellationToken);

    public async Task<ReserveVaultEntryResult> ReserveEntryAsync(VaultEntry entry, int maxEntries, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(VaultTableLocks.EntrySql, cancellationToken);
        if (await context.VaultEntries.CountAsync(cancellationToken) >= maxEntries)
        {
            return ReserveVaultEntryResult.TooManyEntries;
        }

        if (await context.VaultEntries.AnyAsync(existing => existing.ServiceKey == entry.ServiceKey, cancellationToken))
        {
            return ReserveVaultEntryResult.ServiceKeyTaken;
        }

        context.VaultEntries.Add(entry);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ReserveVaultEntryResult.Reserved;
    }

    public async Task<StoreVaultEntryResult> StoreEntryAsync(
        Guid id, int version, byte[] iv, byte[] ciphertext, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var stored = await context.VaultEntries
            .Where(entry => entry.Id == id && entry.Version == version - 1)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(entry => entry.Version, version)
                    .SetProperty(entry => entry.Iv, iv)
                    .SetProperty(entry => entry.Ciphertext, ciphertext)
                    .SetProperty(entry => entry.UpdatedUtc, nowUtc),
                cancellationToken);
        if (stored == 1)
        {
            return StoreVaultEntryResult.Stored;
        }

        return await context.VaultEntries.AnyAsync(entry => entry.Id == id, cancellationToken)
            ? StoreVaultEntryResult.VersionConflict
            : StoreVaultEntryResult.NotFound;
    }

    public async Task<bool> DeleteEntryAsync(Guid id, CancellationToken cancellationToken) =>
        await context.VaultEntries.Where(entry => entry.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.VaultEntries.ExecuteDeleteAsync(cancellationToken);
        await context.ChannelVaults.ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private Task<int> ClearCodeAsync(Expression<Func<ChannelVault, bool>> condition, CancellationToken cancellationToken) =>
        context.ChannelVaults
            .Where(vault => vault.Id == SingleRowIds.ChannelVault)
            .Where(condition)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(vault => vault.PairingCodeHash, (string?)null)
                    .SetProperty(vault => vault.PairingCodeExpiresUtc, (DateTime?)null)
                    .SetProperty(vault => vault.PairingCodeFailures, 0),
                cancellationToken);
}
