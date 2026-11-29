// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Stateless. Decides with a single tool-less LLM call, from platform, sender and subject only, whether a message recognised as bulk
/// deserves the full distillation. It never sees the body, makes one call without a retry, and never throws for a failed call: an
/// answer that is not a clean verdict is reported as no verdict, and a failed call is followed by one probe of the provider (as in
/// the distiller) to tell a provider that cannot be used from a call that failed for another reason. A reference that may not reach a
/// model (<see cref="AiExclusionGuard"/>) is refused with <see cref="Domain.Exceptions.AiExcludedMessageException"/> before any
/// provider call; that is the one exception it throws on purpose.
/// </summary>
public sealed class BulkRelevanceChecker : IBulkRelevanceChecker
{
    public async Task<BulkCheckOutcome> CheckAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, CancellationToken cancellationToken)
    {
        AiExclusionGuard.EnsureAllowed(account, messageRef);
        LLMProviderResponse response;
        try
        {
            response = await llm.Provider.ProcessAsync(BuildRequest(message, llm.ApiModelId), cancellationToken);
        }
        catch (Exception exception) when (LlmCallGuard.IsTransportFailure(exception, cancellationToken))
        {
            return await FailureOutcomeAsync(llm, 0, 0, cancellationToken);
        }

        var inputTokens = TokenCount.Sum(response.Usage.InputTokens);
        var outputTokens = TokenCount.Sum(response.Usage.OutputTokens, response.ReasoningTokens);
        if (!response.Success)
        {
            return await FailureOutcomeAsync(llm, inputTokens, outputTokens, cancellationToken);
        }

        bool? verdict = BulkRelevanceParser.TryParse(response.Content, out var deservesFullLook) ? deservesFullLook : null;
        return new BulkCheckOutcome(verdict, inputTokens, outputTokens);
    }

    private static async Task<BulkCheckOutcome> FailureOutcomeAsync(
        ConfiguredLlm llm, int inputTokens, int outputTokens, CancellationToken cancellationToken)
    {
        var providerWorks = await LlmCallGuard.ProviderWorksAsync(llm, cancellationToken);
        return new BulkCheckOutcome(null, inputTokens, outputTokens, ProviderUnavailable: !providerWorks);
    }

    private static LLMProviderRequest BuildRequest(SourceMessage message, string apiModelId) => new()
    {
        SystemPrompt = BulkRelevancePrompt.SystemText,
        Message = BulkRelevancePrompt.UserText(message),
        ModelId = apiModelId,
        Temperature = BulkCheckDefaults.Temperature,
        MaxTokens = BulkCheckDefaults.MaxOutputTokens,
        ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
    };
}
