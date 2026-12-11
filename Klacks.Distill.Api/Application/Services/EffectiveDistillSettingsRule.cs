// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Merges the stored settings row over the configuration: a stored value wins, a missing one follows the configuration, and a language
/// that is not a short language code becomes the default.
/// </summary>
internal static class EffectiveDistillSettingsRule
{
    /// <param name="stored">The stored row; null when nothing is stored</param>
    /// <param name="options">The configured fallback values</param>
    internal static EffectiveDistillSettings Resolve(DistillSetting? stored, DistillOptions options) =>
        new(
            NoteLanguageRule.Resolve(stored?.NoteLanguage ?? options.NoteLanguage),
            stored?.DailyTokenBudget ?? options.DailyTokenBudget,
            stored?.StartGreeting ?? StartGreetingMode.Model,
            stored?.BriefingSentence ?? true,
            BriefingPauseRule.Resolve(stored?.BriefingPauseHours));
}
