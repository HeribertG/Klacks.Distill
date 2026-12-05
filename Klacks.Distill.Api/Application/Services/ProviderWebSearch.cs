// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one web search of the provider discovery, run only by the owner's request. An answer whose usage shows no search that ran is
/// Failed (charged as answered), so a list the model wrote from memory is never offered as found on the web. The owner's default model
/// searches (DeepSeek: its search model, see <see cref="WebSearchProviders.SearchModelOf"/>), and only when
/// its provider has an adapter (<see cref="WebSearchProviders"/>), is enabled and holds its key (else NotConfigured). No call is made
/// (SkippedBudget) when the usage gate of <see cref="UsageRecordingBreaker"/> is closed, when <see cref="WebSearchLimits.MaxPerDay"/>
/// searches were made today, or when the estimate of <see cref="WebSearchCost"/> does not fit what is left of the daily budget (a
/// budget of 0 allows none). The call sends only the fixed prompt (<see cref="WebSearchLimits.Prompt"/>), nothing of the owner's data.
/// Whatever was spent is written to today's usage at once (<see cref="WebSearchCost.Charge"/>), also when the caller cancels (then the
/// whole estimate counts); a write that fails goes into the tally of the breaker, the search included (so the day cap holds until the process restarts). The answer text is parsed by
/// <see cref="WebProviderAnswerParser"/>: an unusable one is Failed, but still charged. Only counts, the provider id and the kind of a
/// failure are logged, never the text of the answer.
/// </summary>
/// <param name="settings">Default model and stored providers</param>
/// <param name="client">Calls the provider's search tool</param>
/// <param name="usage">Today's token usage and search count</param>
/// <param name="clock">The installation's day</param>
/// <param name="distillSettings">The daily token budget</param>
/// <param name="breaker">Process-wide tally of unstored usage and the usage gate</param>
/// <param name="logger">Receives counts and failure kinds</param>
public sealed class ProviderWebSearch(
    ILlmSettingsRepository settings,
    IProviderWebSearchClient client,
    ILlmUsageRepository usage,
    IDistillClock clock,
    IDistillSettingsProvider distillSettings,
    UsageRecordingBreaker breaker,
    ILogger<ProviderWebSearch> logger)
{
    private const string ReasonSeparator = ", ";
    private const string CountAssignment = "=";

    public async Task<WebSearchRun> RunAsync(CancellationToken cancellationToken)
    {
        var model = await settings.FindDefaultModelAsync(cancellationToken);
        var provider = model is null ? null : await settings.FindProviderAsync(model.ProviderId, cancellationToken);
        if (model is null
            || provider is null
            || !LlmProviderReadiness.IsUsable(model, provider)
            || WebSearchProviders.AdapterOf(provider.ProviderId) is not { } adapter)
        {
            return Finish(WebSearchAvailability.NotConfigured, [], 0);
        }

        var today = clock.Today;
        if (await IsStoppedByBudgetAsync(today, WebSearchCost.Estimate(adapter), cancellationToken))
        {
            return Finish(WebSearchAvailability.SkippedBudget, [], 0, provider.ProviderId);
        }

        var answer = await SearchAsync(provider, WebSearchProviders.SearchModelOf(adapter, model.ApiModelId), adapter, today, cancellationToken);
        var charged = await RecordChargeAsync(today, WebSearchCost.Charge(adapter, answer));
        if (answer.Outcome != WebSearchCallOutcome.Answered || !answer.Searched)
        {
            return Finish(WebSearchAvailability.Failed, [], charged, provider.ProviderId);
        }

        var parse = WebProviderAnswerParser.Parse(answer.Text);
        LogRejections(parse);
        return parse.IsValid
            ? Finish(WebSearchAvailability.Done, parse.Proposals, charged, provider.ProviderId)
            : Finish(WebSearchAvailability.Failed, [], charged, provider.ProviderId);
    }

    private async Task<WebSearchAnswer> SearchAsync(
        LlmProviderSetting provider, string apiModelId, WebSearchAdapter adapter, DateOnly today, CancellationToken cancellationToken)
    {
        try
        {
            return await client.SearchAsync(provider, apiModelId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await RecordChargeAsync(today, WebSearchCost.Charge(adapter, new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed)));
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The web search call of provider {ProviderId} failed ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
            return new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed);
        }
    }

    private async Task<bool> IsStoppedByBudgetAsync(DateOnly today, int estimate, CancellationToken cancellationToken)
    {
        if (breaker.GateClosed
            || await usage.GetWebSearchCountAsync(today, cancellationToken) + breaker.UnwrittenWebSearches(today) >= WebSearchLimits.MaxPerDay)
        {
            return true;
        }

        var budget = (await distillSettings.GetAsync(cancellationToken)).DailyTokenBudget;
        var stored = await usage.GetTotalTokensAsync(today, cancellationToken);
        return !DailyTokenBudgetRule.Fits(stored, breaker.UnwrittenTokens(today), budget, estimate);
    }

    private async Task<int> RecordChargeAsync(DateOnly today, (int InputTokens, int OutputTokens)? charge)
    {
        if (charge is null)
        {
            return 0;
        }

        var (inputTokens, outputTokens) = charge.Value;
        try
        {
            await usage.AddWebSearchAsync(today, inputTokens, outputTokens, CancellationToken.None);
            breaker.RecordSucceededWrite();
        }
        catch (UsageStorageException exception)
        {
            breaker.RecordFailedWebSearchWrite(today, inputTokens, outputTokens);
            logger.LogWarning(
                "The token usage of a web search could not be stored ({ExceptionType}); the search and its tokens are counted in memory",
                exception.InnerException?.GetType().Name);
        }

        return TokenCount.Sum(inputTokens, outputTokens);
    }

    private void LogRejections(WebProviderParse parse)
    {
        if (parse.Rejected.Count > 0)
        {
            logger.LogInformation(
                "Web search candidates dropped: {Reasons}",
                string.Join(ReasonSeparator, parse.Rejected.Select(pair => $"{pair.Key}{CountAssignment}{pair.Value}")));
        }
    }

    private WebSearchRun Finish(
        WebSearchAvailability outcome, IReadOnlyList<WebProviderProposal> proposals, int charged, string? providerId = null)
    {
        logger.LogInformation(
            "Web search of provider {ProviderId}: {Outcome}, {Tokens} tokens charged, {Candidates} candidates",
            providerId, outcome, charged, proposals.Count);
        return new WebSearchRun(outcome, proposals, charged);
    }
}
