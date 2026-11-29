// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Stores the single <c>linked_device_key</c> row. An insert that loses a race against another insert answers false; the caller reads
/// the winner's value.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class LinkedDeviceKeyRepository(DistillDbContext context) : ILinkedDeviceKeyRepository
{
    public async Task<string?> FindProtectedKeyAsync(CancellationToken cancellationToken) =>
        (await context.LinkedDeviceKeys.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == SingleRowIds.LinkedDeviceKey, cancellationToken))?.ProtectedKey;

    public async Task<bool> TryAddAsync(string protectedKey, DateTime createdUtc, CancellationToken cancellationToken)
    {
        var row = new LinkedDeviceKeyRow { Id = SingleRowIds.LinkedDeviceKey, ProtectedKey = protectedKey, CreatedUtc = createdUtc };
        context.LinkedDeviceKeys.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            context.Entry(row).State = EntityState.Detached;
            return false;
        }
    }
}
