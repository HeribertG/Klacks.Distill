// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the owner's passkeys. A new passkey is added in one transaction that first locks the owner row
/// (<see cref="OwnerSessionCheckConstraints.OwnerRowLockSql"/>), so two registrations cannot pass the limit together and a reset that
/// removed the owner adds nothing; a known credential id is refused before the insert (and by the unique index). The use of a passkey is
/// one conditional update on its counter. A removal deletes the row and revokes every other active session in one transaction.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerPasskeyRepository(DistillDbContext context) : IOwnerPasskeyRepository
{
    public async Task<IReadOnlyList<OwnerPasskey>> ListAsync(CancellationToken cancellationToken) =>
        await context.OwnerPasskeys.AsNoTracking()
            .OrderBy(passkey => passkey.CreatedUtc)
            .ThenBy(passkey => passkey.Id)
            .ToListAsync(cancellationToken);

    public Task<OwnerPasskey?> FindByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken) =>
        context.OwnerPasskeys.AsNoTracking().FirstOrDefaultAsync(passkey => passkey.CredentialId == credentialId, cancellationToken);

    public async Task<bool> AddAsync(OwnerPasskey passkey, int maxPasskeys, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var owners = await context.Database
            .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        if (owners.Count != 1
            || await context.OwnerPasskeys.CountAsync(cancellationToken) >= maxPasskeys
            || await context.OwnerPasskeys.AnyAsync(known => known.CredentialId == passkey.CredentialId, cancellationToken))
        {
            return false;
        }

        context.OwnerPasskeys.Add(passkey);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        context.Entry(passkey).State = EntityState.Detached;
        return true;
    }

    public async Task<bool> RecordUseAsync(
        Guid id, long expectedSignCount, long newSignCount, DateTime usedUtc, CancellationToken cancellationToken) =>
        await context.OwnerPasskeys
            .Where(passkey => passkey.Id == id && passkey.SignCount == expectedSignCount)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(passkey => passkey.SignCount, newSignCount)
                    .SetProperty(passkey => passkey.LastUsedUtc, usedUtc),
                cancellationToken) == 1;

    public async Task<bool> RenameAsync(Guid id, string label, CancellationToken cancellationToken) =>
        await context.OwnerPasskeys
            .Where(passkey => passkey.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(passkey => passkey.Label, label), cancellationToken) == 1;

    public async Task<bool> RemoveAsync(Guid id, DateTime removedUtc, Guid keptSessionId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (await context.OwnerPasskeys.Where(passkey => passkey.Id == id).ExecuteDeleteAsync(cancellationToken) != 1)
        {
            return false;
        }

        await context.OwnerSessions
            .Where(session => session.Id != keptSessionId && session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, removedUtc), cancellationToken);
        await context.OwnerSessions
            .Where(session => session.Id == keptSessionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.PasskeyVerifiedUtc, (DateTime?)null), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
