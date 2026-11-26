// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single owner row. The fixed primary key turns a second insert into a unique violation, which is reported as false.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerAccountRepository(DistillDbContext context) : IOwnerAccountRepository
{
    public Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken) =>
        context.OwnerAccounts.AsNoTracking().FirstOrDefaultAsync(owner => owner.Id == SingleRowIds.OwnerAccount, cancellationToken);

    public async Task<bool> TryAddAsync(OwnerAccount owner, CancellationToken cancellationToken)
    {
        if (await context.OwnerAccounts.AnyAsync(cancellationToken))
        {
            return false;
        }

        var entry = context.OwnerAccounts.Add(owner);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public async Task<bool> SavePasswordAsync(
        string passwordHash, string securityStamp, DateTime changedUtc, CancellationToken cancellationToken) =>
        await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(owner => owner.PasswordHash, passwordHash)
                    .SetProperty(owner => owner.SecurityStamp, securityStamp)
                    .SetProperty(owner => owner.PasswordChangedUtc, changedUtc),
                cancellationToken) == 1;

    public async Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash, CancellationToken cancellationToken) =>
        await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount && owner.PasswordHash == verifiedPasswordHash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.PasswordHash, passwordHash), cancellationToken) == 1;

    public async Task<bool> SaveSecurityStampAsync(string securityStamp, CancellationToken cancellationToken) =>
        await context.OwnerAccounts
            .Where(owner => owner.Id == SingleRowIds.OwnerAccount)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.SecurityStamp, securityStamp), cancellationToken) == 1;
}
