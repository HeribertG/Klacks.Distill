// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single settings row. An insert that loses a race against another insert is repeated once as an update. The assistant's
/// masking switch is written only when the caller names it: a save without it keeps the stored value, and a first save without it
/// stores the switch on.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class DistillSettingsRepository(DistillDbContext context) : IDistillSettingsRepository
{
    public Task<DistillSetting?> FindAsync(CancellationToken cancellationToken) =>
        context.DistillSettings.AsNoTracking().FirstOrDefaultAsync(setting => setting.Id == SingleRowIds.DistillSetting, cancellationToken);

    public async Task SaveAsync(
        string noteLanguage, int dailyTokenBudget, bool? assistantPseudonymize, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (await UpdateAsync(noteLanguage, dailyTokenBudget, assistantPseudonymize, updatedUtc, cancellationToken))
        {
            return;
        }

        var entry = context.DistillSettings.Add(new DistillSetting
        {
            Id = SingleRowIds.DistillSetting, NoteLanguage = noteLanguage, DailyTokenBudget = dailyTokenBudget,
            AssistantPseudonymize = assistantPseudonymize ?? true, UpdatedUtc = updatedUtc,
        });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            await UpdateAsync(noteLanguage, dailyTokenBudget, assistantPseudonymize, updatedUtc, cancellationToken);
        }
    }

    private async Task<bool> UpdateAsync(
        string noteLanguage, int dailyTokenBudget, bool? assistantPseudonymize, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        var row = context.DistillSettings.Where(setting => setting.Id == SingleRowIds.DistillSetting);
        var updated = assistantPseudonymize is { } value
            ? await row.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.NoteLanguage, noteLanguage)
                    .SetProperty(setting => setting.DailyTokenBudget, dailyTokenBudget)
                    .SetProperty(setting => setting.AssistantPseudonymize, value)
                    .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
                cancellationToken)
            : await row.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.NoteLanguage, noteLanguage)
                    .SetProperty(setting => setting.DailyTokenBudget, dailyTokenBudget)
                    .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
                cancellationToken);
        return updated == 1;
    }
}
