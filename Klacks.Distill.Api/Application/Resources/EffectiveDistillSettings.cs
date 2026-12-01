// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The values a pass uses: the stored value when there is one, else the configuration.
/// </summary>
/// <param name="NoteLanguage">Language code in which notes are written; always a valid short code</param>
/// <param name="DailyTokenBudget">Tokens per day after which no LLM call is made; 0 allows no LLM call at all</param>
/// <param name="AssistantPseudonymize">Whether the assistant masks names, addresses, numbers and links in its model requests; on unless the owner turned it off</param>
public sealed record EffectiveDistillSettings(string NoteLanguage, int DailyTokenBudget, bool AssistantPseudonymize = true);
