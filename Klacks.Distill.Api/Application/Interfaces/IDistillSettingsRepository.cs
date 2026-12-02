// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the single settings row.
/// </summary>
public interface IDistillSettingsRepository
{
    Task<DistillSetting?> FindAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Inserts or replaces the settings row.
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
}
