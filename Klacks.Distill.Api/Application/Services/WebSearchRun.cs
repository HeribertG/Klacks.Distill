// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The result of one web search of the provider discovery.
/// </summary>
/// <param name="Outcome">What became of the search</param>
/// <param name="Proposals">The proposed providers, before the comparison with the known ones; empty unless Done</param>
/// <param name="TokensCharged">Tokens written to today's usage for this search</param>
public sealed record WebSearchRun(WebSearchAvailability Outcome, IReadOnlyList<WebProviderProposal> Proposals, int TokensCharged);
