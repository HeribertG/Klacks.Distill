// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single owner row. The fixed primary key turns a second insert into a unique violation, which is reported as false. A
/// password change updates the row (which holds its row lock until the commit) and revokes every other session in one transaction, so a
/// sign-in that locks the row to add its session either comes first and is revoked, or sees the new hash.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerAccountRepository(DistillDbContext context) : IOwnerAccountRepository
{
    public Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken) =>
        context.OwnerAccounts.AsNoTracking().FirstOrDefaultAsync(owner => owner.Id == SingleRowIds.OwnerAccount, cancellationToken);

    public Task<bool> TryAddAsync(OwnerAccount owner, CancellationToken cancellationToken) =>
        TryAddAsync(owner, [], null, cancellationToken);

    public async Task<bool> TryAddAsync(
        OwnerAccount owner, IReadOnlyList<OwnerRecoveryCode> recoveryCodes, OwnerPasskey? firstPasskey, CancellationToken cancellationToken)
    {
        if (await context.OwnerAccounts.AnyAsync(cancellationToken))
        {
            return false;
        }

        var entry = context.OwnerAccounts.Add(owner);
        context.OwnerRecoveryCodes.AddRange(recoveryCodes);
        if (firstPasskey is not null)
        {
            context.OwnerPasskeys.Add(firstPasskey);
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            if (firstPasskey is not null)
            {
                context.Entry(firstPasskey).State = EntityState.Detached;
            }

            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            foreach (var code in recoveryCodes)
            {
                context.Entry(code).State = EntityState.Detached;
            }

            if (firstPasskey is not null)
            {
                context.Entry(firstPasskey).State = EntityState.Detached;
            }

            return false;
        }
    }

    public async Task<bool> SavePasswordAsync(
        string passwordHash, DateTime changedUtc, Guid keptSessionId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var changed = await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(owner => owner.PasswordHash, passwordHash)
                    .SetProperty(owner => owner.PasswordChangedUtc, changedUtc),
                cancellationToken);
        if (changed != 1)
        {
            return false;
        }

        await context.OwnerSessions
            .Where(session => session.Id != keptSessionId && session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, changedUtc), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash, CancellationToken cancellationToken) =>
        await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount && owner.PasswordHash == verifiedPasswordHash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.PasswordHash, passwordHash), cancellationToken) == 1;
}
