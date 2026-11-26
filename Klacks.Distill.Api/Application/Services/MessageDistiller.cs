// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Stateless. Distills one message into a note with a single LLM call that offers no tools. A crafted message can
/// therefore distort a note at worst; it cannot trigger an action. A failure of the provider itself (an error result,
/// an unreachable endpoint, a timeout) is reported as an unavailable provider, not as a bad message. The caller passes the LLM it resolved
/// once for the whole pass (provider and API model id of the default model).
/// </summary>
public sealed class MessageDistiller : IMessageDistiller
{
    public async Task<DistillOutcome> DistillAsync(ConfiguredLlm llm, SourceMessage message, CancellationToken cancellationToken)
    {
        var inputTokens = 0;
        var outputTokens = 0;

        for (var attempt = 0; attempt < DistillerDefaults.MaxAttempts; attempt++)
        {
            LLMProviderResponse response;
            try
            {
                response = await llm.Provider.ProcessAsync(BuildRequest(message, llm.ApiModelId), cancellationToken);
            }
            catch (Exception exception) when (IsTransportFailure(exception, cancellationToken))
            {
                return new DistillOutcome(null, inputTokens, outputTokens, ProviderUnavailable: true);
            }

            inputTokens += response.Usage.InputTokens;
            outputTokens += response.Usage.OutputTokens;

            if (!response.Success)
            {
                return new DistillOutcome(null, inputTokens, outputTokens, ProviderUnavailable: true);
            }

            if (DistilledNoteParser.TryParse(response.Content, out var note))
            {
                return new DistillOutcome(note, inputTokens, outputTokens);
            }
        }

        return new DistillOutcome(null, inputTokens, outputTokens);
    }

    private static LLMProviderRequest BuildRequest(SourceMessage message, string apiModelId) => new()
    {
        SystemPrompt = DistillerPrompt.SystemText,
        Message = DistillerPrompt.UserText(message),
        ModelId = apiModelId,
        Temperature = DistillerDefaults.Temperature,
        MaxTokens = DistillerDefaults.MaxOutputTokens,
        ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
    };

    private static bool IsTransportFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or TimeoutException
        || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
