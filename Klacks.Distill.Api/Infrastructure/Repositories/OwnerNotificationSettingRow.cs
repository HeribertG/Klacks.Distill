// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Writes the single settings row, creating it first when it does not exist, with the database defaults for every other column. The
/// write is tried; when it touched no row, the row is added and the write is tried again. An insert that loses a race against another
/// insert leaves one row and the write goes on against it, so two first writes that race both succeed.
/// </summary>
internal static class OwnerNotificationSettingRow
{
    /// <param name="context">Database context of the current scope</param>
    /// <param name="nowUtc">Time written to the row when it is created</param>
    /// <param name="update">The write, returning how many rows it changed</param>
    internal static async Task UpdateOrCreateAsync(
        DistillDbContext context, DateTime nowUtc, Func<Task<int>> update, CancellationToken cancellationToken)
    {
        if (await update() > 0)
        {
            return;
        }

        await AddAsync(context, nowUtc, cancellationToken);
        await update();
    }

    /// <summary>
    /// Creates the row when it does not exist, for a caller that locks the row inside its own transaction right afterwards. A lost
    /// insert race throws (the transaction is aborted by it anyway); the next call finds the row.
    /// </summary>
    /// <param name="context">Database context of the current scope</param>
    /// <param name="nowUtc">Time written to the row when it is created</param>
    internal static async Task EnsureAsync(DistillDbContext context, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (await context.OwnerNotificationSettings.AnyAsync(setting => setting.Id == SingleRowIds.OwnerNotificationSetting, cancellationToken))
        {
            return;
        }

        var entry = context.OwnerNotificationSettings.Add(
            new OwnerNotificationSetting { Id = SingleRowIds.OwnerNotificationSetting, UpdatedUtc = nowUtc });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    private static async Task AddAsync(DistillDbContext context, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var entry = context.OwnerNotificationSettings.Add(
            new OwnerNotificationSetting { Id = SingleRowIds.OwnerNotificationSetting, UpdatedUtc = nowUtc });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
        }

        entry.State = EntityState.Detached;
    }
}
