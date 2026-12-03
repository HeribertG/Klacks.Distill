// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The values a pass uses: the stored value when there is one, else the configuration.
/// </summary>
/// <param name="NoteLanguage">Language code in which notes are written; always a valid short code</param>
/// <param name="DailyTokenBudget">Tokens per day after which no LLM call is made; 0 allows no LLM call at all</param>
/// <param name="StartGreeting">What the start greeting of the assistant may do; the model unless the owner chose otherwise</param>
public sealed record EffectiveDistillSettings(
    string NoteLanguage, int DailyTokenBudget, StartGreetingMode StartGreeting);
