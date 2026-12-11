// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single settings row. An insert that loses a race against another insert is repeated once as an update. Each save writes
/// only its own columns, so the language and budget save never overwrites the polling columns and the other way round. Following the UI
/// language writes only while the note language is not the owner's own choice.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class DistillSettingsRepository(DistillDbContext context) : IDistillSettingsRepository
{
    public Task<DistillSetting?> FindAsync(CancellationToken cancellationToken) =>
        context.DistillSettings.AsNoTracking().FirstOrDefaultAsync(setting => setting.Id == SingleRowIds.DistillSetting, cancellationToken);

    public Task SaveAsync(string noteLanguage, int dailyTokenBudget, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            setters => setters
                .SetProperty(setting => setting.NoteLanguage, noteLanguage)
                .SetProperty(setting => setting.DailyTokenBudget, dailyTokenBudget)
                .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
            new DistillSetting
            {
                Id = SingleRowIds.DistillSetting, NoteLanguage = noteLanguage, DailyTokenBudget = dailyTokenBudget, UpdatedUtc = updatedUtc,
            },
            cancellationToken);

    public Task SavePollingAsync(bool autoPollingEnabled, int pollIntervalMinutes, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            setters => setters
                .SetProperty(setting => setting.AutoPollingEnabled, autoPollingEnabled)
                .SetProperty(setting => setting.PollIntervalMinutes, pollIntervalMinutes)
                .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
            new DistillSetting
            {
                Id = SingleRowIds.DistillSetting, AutoPollingEnabled = autoPollingEnabled, PollIntervalMinutes = pollIntervalMinutes, UpdatedUtc = updatedUtc,
            },
            cancellationToken);

    public Task SaveDailyTokenBudgetAsync(int dailyTokenBudget, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            setters => setters
                .SetProperty(setting => setting.DailyTokenBudget, dailyTokenBudget)
                .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
            new DistillSetting { Id = SingleRowIds.DistillSetting, DailyTokenBudget = dailyTokenBudget, UpdatedUtc = updatedUtc },
            cancellationToken);

    public Task SaveNoteLanguageAsync(string noteLanguage, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            setters => setters
                .SetProperty(setting => setting.NoteLanguage, noteLanguage)
                .SetProperty(setting => setting.NoteLanguageChosen, true)
                .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
            new DistillSetting
            {
                Id = SingleRowIds.DistillSetting, NoteLanguage = noteLanguage, NoteLanguageChosen = true, UpdatedUtc = updatedUtc,
            },
            cancellationToken);

    public async Task<bool> FollowUiLanguageAsync(string uiLanguage, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        if (await FollowAsync(uiLanguage, updatedUtc, cancellationToken))
        {
            return true;
        }

        if (await context.DistillSettings.AnyAsync(setting => setting.Id == SingleRowIds.DistillSetting, cancellationToken))
        {
            return false;
        }

        var entry = context.DistillSettings.Add(
            new DistillSetting { Id = SingleRowIds.DistillSetting, NoteLanguage = uiLanguage, UpdatedUtc = updatedUtc });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            return await FollowAsync(uiLanguage, updatedUtc, cancellationToken);
        }
    }

    public Task SaveAutoPollingAsync(bool autoPollingEnabled, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            setters => setters
                .SetProperty(setting => setting.AutoPollingEnabled, autoPollingEnabled)
                .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
            new DistillSetting { Id = SingleRowIds.DistillSetting, AutoPollingEnabled = autoPollingEnabled, UpdatedUtc = updatedUtc },
            cancellationToken);

    public Task SavePollIntervalAsync(int pollIntervalMinutes, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            setters => setters
                .SetProperty(setting => setting.PollIntervalMinutes, pollIntervalMinutes)
                .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
            new DistillSetting { Id = SingleRowIds.DistillSetting, PollIntervalMinutes = pollIntervalMinutes, UpdatedUtc = updatedUtc },
            cancellationToken);

    public Task SaveStartGreetingAsync(StartGreetingMode startGreeting, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            setters => setters
                .SetProperty(setting => setting.StartGreeting, startGreeting)
                .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
            new DistillSetting { Id = SingleRowIds.DistillSetting, StartGreeting = startGreeting, UpdatedUtc = updatedUtc },
            cancellationToken);

    public Task SaveBriefingAsync(bool sentenceEnabled, int pauseHours, DateTime updatedUtc, CancellationToken cancellationToken) =>
        UpsertAsync(
            setters => setters
                .SetProperty(setting => setting.BriefingSentence, sentenceEnabled)
                .SetProperty(setting => setting.BriefingPauseHours, pauseHours)
                .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
            new DistillSetting
            {
                Id = SingleRowIds.DistillSetting, BriefingSentence = sentenceEnabled, BriefingPauseHours = pauseHours, UpdatedUtc = updatedUtc,
            },
            cancellationToken);

    private async Task UpsertAsync(
        Action<UpdateSettersBuilder<DistillSetting>> setters,
        DistillSetting row,
        CancellationToken cancellationToken)
    {
        if (await UpdateAsync(setters, cancellationToken))
        {
            return;
        }

        var entry = context.DistillSettings.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            await UpdateAsync(setters, cancellationToken);
        }
    }

    private async Task<bool> FollowAsync(string uiLanguage, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.DistillSettings
            .Where(setting => setting.Id == SingleRowIds.DistillSetting && !setting.NoteLanguageChosen)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.NoteLanguage, uiLanguage)
                    .SetProperty(setting => setting.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;

    private async Task<bool> UpdateAsync(
        Action<UpdateSettersBuilder<DistillSetting>> setters,
        CancellationToken cancellationToken) =>
        await context.DistillSettings
            .Where(setting => setting.Id == SingleRowIds.DistillSetting)
            .ExecuteUpdateAsync(setters, cancellationToken) == 1;
}
