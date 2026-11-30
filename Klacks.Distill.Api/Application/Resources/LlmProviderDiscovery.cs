// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of the provider discovery.
/// </summary>
/// <param name="WebSearch">What became of the web search; NotAvailable when none was asked for</param>
/// <param name="Candidates">Catalog candidates first, then web candidates</param>
/// <param name="WebSearchTokensCharged">Tokens the web search wrote to today's usage; left out of the JSON when no search was asked for</param>
public sealed record LlmProviderDiscovery(
    WebSearchAvailability WebSearch,
    List<LlmProviderCandidate> Candidates,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? WebSearchTokensCharged = null);
