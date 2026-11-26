// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Stateless. Distills one message into a note with a single LLM call that offers no tools. A crafted message can
/// therefore distort a note at worst; it cannot trigger an action. A failed call (an error result, an unreachable endpoint, a timeout)
/// is followed by one probe of the provider: if the probe passes the message is at fault (no note, attempt counted), otherwise the
/// provider is reported as unavailable. The probe result carries no token counts, so probe tokens are not counted. The caller passes the LLM it resolved
/// once for the whole pass (provider and API model id of the default model).
/// </summary>
/// <param name="options">Holds the language in which notes are written</param>
public sealed class MessageDistiller(IOptions<DistillOptions> options) : IMessageDistiller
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
                response = await llm.Provider.ProcessAsync(BuildRequest(message, llm.ApiModelId, options.Value.NoteLanguage), cancellationToken);
            }
            catch (Exception exception) when (IsTransportFailure(exception, cancellationToken))
            {
                return await FailureOutcomeAsync(llm, inputTokens, outputTokens, cancellationToken);
            }

            inputTokens += response.Usage.InputTokens;
            outputTokens += response.Usage.OutputTokens;

            if (!response.Success)
            {
                return await FailureOutcomeAsync(llm, inputTokens, outputTokens, cancellationToken);
            }

            if (DistilledNoteParser.TryParse(response.Content, out var note))
            {
                return new DistillOutcome(note, inputTokens, outputTokens);
            }
        }

        return new DistillOutcome(null, inputTokens, outputTokens);
    }

    private static async Task<DistillOutcome> FailureOutcomeAsync(
        ConfiguredLlm llm, int inputTokens, int outputTokens, CancellationToken cancellationToken)
    {
        var providerWorks = await ProviderWorksAsync(llm, cancellationToken);
        return new DistillOutcome(null, inputTokens, outputTokens, ProviderUnavailable: !providerWorks);
    }

    private static async Task<bool> ProviderWorksAsync(ConfiguredLlm llm, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var probe = await llm.Provider.TestModelAsync(llm.ApiModelId);
            return probe is { Passed: true };
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private static LLMProviderRequest BuildRequest(SourceMessage message, string apiModelId, string noteLanguage) => new()
    {
        SystemPrompt = DistillerPrompt.SystemText(noteLanguage),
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
