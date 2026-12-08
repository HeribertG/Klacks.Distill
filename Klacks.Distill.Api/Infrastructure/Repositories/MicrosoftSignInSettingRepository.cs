// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single row with the owner's own Microsoft application id. An insert that loses a race against another insert is
/// repeated once as an update.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class MicrosoftSignInSettingRepository(DistillDbContext context) : IMicrosoftSignInSettingRepository
{
    public async Task<string?> FindClientIdAsync(CancellationToken cancellationToken) =>
        await context.MicrosoftSignInSettings.AsNoTracking()
            .Where(setting => setting.Id == SingleRowIds.MicrosoftSignInSetting)
            .Select(setting => setting.ClientId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task SetClientIdAsync(string clientId, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (await UpdateAsync(clientId, updatedUtc, cancellationToken))
        {
            return;
        }

        var entry = context.MicrosoftSignInSettings.Add(
            new MicrosoftSignInSetting { Id = SingleRowIds.MicrosoftSignInSetting, ClientId = clientId, UpdatedUtc = updatedUtc });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            await UpdateAsync(clientId, updatedUtc, cancellationToken);
        }
    }

    public async Task ClearAsync(CancellationToken cancellationToken) =>
        await context.MicrosoftSignInSettings
            .Where(setting => setting.Id == SingleRowIds.MicrosoftSignInSetting)
            .ExecuteDeleteAsync(cancellationToken);

    private async Task<bool> UpdateAsync(string clientId, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.MicrosoftSignInSettings
            .Where(setting => setting.Id == SingleRowIds.MicrosoftSignInSetting)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(setting => setting.ClientId, clientId).SetProperty(setting => setting.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;
}
