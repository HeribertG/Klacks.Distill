// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What one web search call to a provider came back with. The string form shows the outcome only, never the model's text.
/// </summary>
/// <param name="Outcome">Whether the call was never sent, was refused, was sent without a usable answer, or was answered</param>
/// <param name="Text">The final text of the model; only for <see cref="WebSearchCallOutcome.Answered"/></param>
/// <param name="InputTokens">Input tokens the provider reported; null when it reported none</param>
/// <param name="OutputTokens">Output tokens the provider reported; null when it reported none</param>
/// <param name="Searched">True when the provider's usage reports at least one web search that ran</param>
public sealed record WebSearchAnswer(
    WebSearchCallOutcome Outcome, string? Text = null, int? InputTokens = null, int? OutputTokens = null, bool Searched = false)
{
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Outcome)).Append(Assignment).Append(Outcome);
        return true;
    }
}
