// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The effective settings together with the tokens used today, for the settings page.
/// </summary>
/// <param name="NoteLanguage">Effective note language code</param>
/// <param name="DailyTokenBudget">Effective daily token budget</param>
/// <param name="TokensUsedToday">Input and output tokens used so far today</param>
/// <param name="AssistantPseudonymize">Whether the assistant masks names, addresses, numbers and links in its model requests</param>
public sealed record DistillSettingsSummary(
    string NoteLanguage, int DailyTokenBudget, int TokensUsedToday, bool AssistantPseudonymize = true);
