// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The daily token budget of the assistant, shared with the mail processing. Before a round it asks whether a call that may spend the
/// estimated tokens still fits into what the day has left (the stored usage plus the tokens of this process whose usage could not be
/// stored), and refuses while the usage cannot be recorded at all (the breaker's gate is closed), because a call that cannot be counted
/// cannot be held to the budget. After a round it stores the tokens of the call (RecordCallAsync: the tokens the provider reported, or
/// an estimate from the characters of the request and the answer when it reported none); a write the database refuses goes into the breaker's
/// tally like in the pipeline. The write is never cancelled: a call that was made is paid for. The log carries counts only.
/// @param usage - Reads and stores the day's usage
/// @param settings - The effective daily budget
/// @param breaker - The process-wide tally of usage that could not be stored
/// @param clock - Names the installation's day
/// @param logger - Receives the count of a refused write
/// </summary>

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Application.Assistant;

internal sealed class AssistantUsageMeter(
    ILlmUsageRepository usage, IDistillSettingsProvider settings, UsageRecordingBreaker breaker, IDistillClock clock, ILogger logger)
{
    internal async Task<AssistantErrorCode?> CheckAsync(int estimatedTokens, CancellationToken cancellationToken)
    {
        if (breaker.GateClosed)
        {
            return AssistantErrorCode.Internal;
        }

        var day = clock.Today;
        var fits = DailyTokenBudgetRule.Fits(
            await usage.GetTotalTokensAsync(day, cancellationToken),
            breaker.UnwrittenTokens(day),
            (await settings.GetAsync(cancellationToken)).DailyTokenBudget,
            estimatedTokens);
        return fits ? null : AssistantErrorCode.BudgetUsedUp;
    }

    internal async Task<(int Input, int Output)> RecordCallAsync(LLMProviderResponse? response, int requestChars)
    {
        int input;
        int output;
        if (response is { Usage.TotalTokens: > 0 } reported)
        {
            var usageOfCall = reported.Usage;
            input = TokenCount.Sum(usageOfCall.InputTokens, usageOfCall.CacheCreationInputTokens, usageOfCall.CacheReadInputTokens);
            output = TokenCount.Sum(usageOfCall.OutputTokens, reported.ReasoningTokens);
        }
        else
        {
            input = UsageEstimate.Tokens(requestChars);
            output = UsageEstimate.Tokens(response?.Content.Length ?? 0);
        }

        await RecordAsync(input, output);
        return (input, output);
    }

    internal async Task RecordAsync(int inputTokens, int outputTokens)
    {
        var day = clock.Today;
        try
        {
            await usage.AddAsync(day, inputTokens, outputTokens, CancellationToken.None);
            breaker.RecordSucceededWrite();
        }
        catch (UsageStorageException exception)
        {
            breaker.RecordFailedWrite(day, inputTokens, outputTokens);
            logger.LogWarning(
                "The token usage of an assistant call could not be stored ({ExceptionType}); its {Tokens} tokens are counted in memory",
                exception.InnerException?.GetType().Name, inputTokens + outputTokens);
        }
    }
}
