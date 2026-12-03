// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The effective settings together with the tokens used today, for the settings page.
/// </summary>
/// <param name="NoteLanguage">Effective note language code</param>
/// <param name="DailyTokenBudget">Effective daily token budget</param>
/// <param name="TokensUsedToday">Input and output tokens used so far today</param>
/// <param name="StartGreeting">Effective mode of the start greeting: Off, TemplateOnly or Model</param>
public sealed record DistillSettingsSummary(string NoteLanguage, int DailyTokenBudget, int TokensUsedToday, StartGreetingMode StartGreeting);
