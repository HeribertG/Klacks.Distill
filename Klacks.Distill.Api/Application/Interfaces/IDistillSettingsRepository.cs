// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the single settings row.
/// </summary>
public interface IDistillSettingsRepository
{
    Task<DistillSetting?> FindAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Inserts or replaces the settings row. It does not mark the language as the owner's choice: a language the owner chose goes
    /// through <see cref="SaveNoteLanguageAsync"/>.
    /// </summary>
    /// <param name="noteLanguage">Validated note language code</param>
    /// <param name="dailyTokenBudget">Daily token budget</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SaveAsync(string noteLanguage, int dailyTokenBudget, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the settings row or replaces only its polling columns; language and budget stay as they are.
    /// </summary>
    /// <param name="autoPollingEnabled">The owner's switch for automatic reading</param>
    /// <param name="pollIntervalMinutes">Minutes between two automatic passes</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SavePollingAsync(bool autoPollingEnabled, int pollIntervalMinutes, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the daily token budget only. Without a stored row it inserts one that holds only the budget, so the note language
    /// keeps following the configuration.
    /// </summary>
    Task SaveDailyTokenBudgetAsync(int dailyTokenBudget, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the note language only and marks it as the owner's own choice, so the UI language no longer moves it. Without a stored
    /// row it inserts one that holds only the language and the mark, so the budget keeps following the configuration.
    /// </summary>
    Task SaveNoteLanguageAsync(string noteLanguage, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Makes the note language follow the UI language: writes it only while the owner has not chosen a note language himself, in one
    /// conditional write. Without a stored row it inserts one that holds only the language, not marked as chosen.
    /// </summary>
    /// <returns>True when the language was written; false when the owner's own choice stays</returns>
    Task<bool> FollowUiLanguageAsync(string uiLanguage, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the owner's switch for automatic reading only; without a stored row it inserts one that holds only the switch.
    /// </summary>
    Task SaveAutoPollingAsync(bool autoPollingEnabled, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the polling interval only; without a stored row it inserts one that holds only the interval (the switch stays on).
    /// </summary>
    Task SavePollIntervalAsync(int pollIntervalMinutes, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the briefing columns only (the switch of the briefing sentence and the pause); without a stored row it inserts one that
    /// holds only them, so every other value keeps following the configuration.
    /// </summary>
    Task SaveBriefingAsync(bool sentenceEnabled, int pauseHours, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the start greeting mode only; without a stored row it inserts one that holds only the mode, so every other value keeps
    /// following the configuration.
    /// </summary>
    Task SaveStartGreetingAsync(StartGreetingMode startGreeting, DateTime updatedUtc, CancellationToken cancellationToken);
}
