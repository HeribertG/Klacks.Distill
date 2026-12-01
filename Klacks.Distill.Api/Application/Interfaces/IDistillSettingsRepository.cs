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
    /// <param name="assistantPseudonymize">The assistant's masking switch; null keeps the stored value (on for a first save)</param>
    /// <param name="updatedUtc">Time of the change</param>
    Task SaveAsync(string noteLanguage, int dailyTokenBudget, bool? assistantPseudonymize, DateTime updatedUtc, CancellationToken cancellationToken);
}
