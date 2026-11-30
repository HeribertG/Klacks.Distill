// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// What a provider web search costs the daily token budget. The estimate before the call is the prompt (one token per character, an
/// upper bound), <see cref="WebSearchLimits.ResultTokenAllowance"/> per possible search, the output limit, and the token equivalent of
/// the fee of every possible search. The charge after the call is the reported input plus the equivalent of every possible search,
/// and the reported output; a call that was sent but reported no usage (or none that can be trusted: timed out, unreadable, a
/// provider error after the answer began) counts the whole estimate, with the output limit as its output share; a call that was
/// never sent or was refused costs nothing.
/// </summary>
internal static class WebSearchCost
{
    internal static int Estimate(WebSearchAdapter adapter) =>
        WebSearchLimits.Prompt.Length
        + (WebSearchLimits.MaxUsesPerCall * WebSearchLimits.ResultTokenAllowance)
        + WebSearchLimits.MaxOutputTokens
        + FeeEquivalent(adapter);

    /// <returns>The input and output tokens to write to the day, or null when nothing was spent</returns>
    internal static (int InputTokens, int OutputTokens)? Charge(WebSearchAdapter adapter, WebSearchAnswer answer)
    {
        if (answer.Outcome is WebSearchCallOutcome.NotSent or WebSearchCallOutcome.Refused)
        {
            return null;
        }

        if (answer is { Outcome: WebSearchCallOutcome.Answered, InputTokens: { } input, OutputTokens: { } output })
        {
            return (TokenCount.Sum(input, FeeEquivalent(adapter)), output);
        }

        return (Estimate(adapter) - WebSearchLimits.MaxOutputTokens, WebSearchLimits.MaxOutputTokens);
    }

    private static int FeeEquivalent(WebSearchAdapter adapter) =>
        WebSearchLimits.MaxUsesPerCall * (adapter == WebSearchAdapter.Anthropic
            ? WebSearchLimits.AnthropicTokenEquivalent
            : WebSearchLimits.DeepSeekTokenEquivalent);
}
