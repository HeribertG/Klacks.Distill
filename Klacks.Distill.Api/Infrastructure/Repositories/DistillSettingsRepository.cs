// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single settings row. An insert that loses a race against another insert is repeated once as an update.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class DistillSettingsRepository(DistillDbContext context) : IDistillSettingsRepository
{
    public Task<DistillSetting?> FindAsync(CancellationToken cancellationToken) =>
        context.DistillSettings.AsNoTracking().FirstOrDefaultAsync(setting => setting.Id == SingleRowIds.DistillSetting, cancellationToken);

    public async Task SaveAsync(string noteLanguage, int dailyTokenBudget, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (await UpdateAsync(noteLanguage, dailyTokenBudget, updatedUtc, cancellationToken))
        {
            return;
        }

        var entry = context.DistillSettings.Add(new DistillSetting
        {
            Id = SingleRowIds.DistillSetting, NoteLanguage = noteLanguage, DailyTokenBudget = dailyTokenBudget, UpdatedUtc = updatedUtc,
        });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            await UpdateAsync(noteLanguage, dailyTokenBudget, updatedUtc, cancellationToken);
        }
    }

    private async Task<bool> UpdateAsync(string noteLanguage, int dailyTokenBudget, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.DistillSettings
            .Where(setting => setting.Id == SingleRowIds.DistillSetting)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.NoteLanguage, noteLanguage)
                    .SetProperty(setting => setting.DailyTokenBudget, dailyTokenBudget)
                    .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;
}
