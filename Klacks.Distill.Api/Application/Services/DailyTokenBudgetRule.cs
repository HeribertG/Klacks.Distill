// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one rule of the daily token budget, shared by the pass and the model update: the day's stored usage plus the tokens of this
/// process whose usage could not be stored, against the budget. A budget of 0 is always used up.
/// </summary>
internal static class DailyTokenBudgetRule
{
    /// <param name="storedTokens">Input and output tokens stored for the day</param>
    /// <param name="unwrittenTokens">Tokens of the day whose usage could not be stored (<see cref="UsageRecordingBreaker.UnwrittenTokens"/>)</param>
    /// <param name="budget">The daily token budget</param>
    internal static bool IsUsedUp(int storedTokens, int unwrittenTokens, int budget) => (long)storedTokens + unwrittenTokens >= budget;

    /// <summary>
    /// True when a call that may spend <paramref name="estimatedTokens"/> still fits into what is left of the day.
    /// </summary>
    /// <param name="storedTokens">Input and output tokens stored for the day</param>
    /// <param name="unwrittenTokens">Tokens of the day whose usage could not be stored</param>
    /// <param name="budget">The daily token budget</param>
    /// <param name="estimatedTokens">The most the call may spend</param>
    internal static bool Fits(int storedTokens, int unwrittenTokens, int budget, int estimatedTokens) =>
        (long)storedTokens + unwrittenTokens + estimatedTokens <= budget;
}
