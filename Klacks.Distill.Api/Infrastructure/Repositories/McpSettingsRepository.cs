// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single MCP settings row and reads the main switch from it on every call. An insert that loses a race against another
/// insert is repeated once as an update.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class McpSettingsRepository(DistillDbContext context) : IMcpSettingsRepository, IMcpSettingsReader
{
    public async Task<bool> IsEnabledAsync(CancellationToken cancellationToken) =>
        await context.McpSettings.AsNoTracking()
            .Where(setting => setting.Id == SingleRowIds.McpSetting)
            .Select(setting => setting.Enabled)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task SetEnabledAsync(bool enabled, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (await UpdateAsync(enabled, updatedUtc, cancellationToken))
        {
            return;
        }

        var entry = context.McpSettings.Add(new McpSetting { Id = SingleRowIds.McpSetting, Enabled = enabled, UpdatedUtc = updatedUtc });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            await UpdateAsync(enabled, updatedUtc, cancellationToken);
        }
    }

    private async Task<bool> UpdateAsync(bool enabled, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.McpSettings
            .Where(setting => setting.Id == SingleRowIds.McpSetting)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(setting => setting.Enabled, enabled).SetProperty(setting => setting.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;
}
