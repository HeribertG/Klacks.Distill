// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Stateless. Distills one message into a note with a single LLM call that offers no tools. A crafted message can
/// therefore distort a note at worst; it cannot trigger an action. A failed call (an error result, an unreachable endpoint, a timeout)
/// is followed by one probe of the provider: if the probe passes the message is at fault (no note, attempt counted), otherwise the
/// provider is reported as unavailable. The probe result carries no token counts, so probe tokens are not counted. The caller passes the LLM it resolved
/// once for the whole pass (provider and API model id of the default model) and the language of the note; only a short language code can reach the prompt.
/// The caller also passes the message's reference and its account; a reference that may not reach a model is refused with
/// <see cref="Domain.Exceptions.AiExcludedMessageException"/> before any provider call (<see cref="AiExclusionGuard"/>), and so is a
/// chat message whose context holds a line of a message excluded from AI (the caller passes the excluded external ids of the account).
/// A chat message (one with a chat context) gets the chat prompt (<see cref="ChatDistillerPrompt"/>). With the briefing sentence
/// switched on the same call asks for one more field, the secretary sentence of the briefing; switched off, the prompt is the one
/// without it and a sentence the model writes anyway is dropped.
/// </summary>
public sealed class MessageDistiller : IMessageDistiller
{
    public async Task<DistillOutcome> DistillAsync(
        ConfiguredLlm llm, SourceAccount account, MessageRef messageRef, SourceMessage message, string noteLanguage,
        bool briefingSentence, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken)
    {
        AiExclusionGuard.EnsureAllowed(account, messageRef);
        AiExclusionGuard.EnsureContextAllowed(messageRef, message.Context, aiExcludedExternalIds);
        var inputTokens = 0;
        var outputTokens = 0;

        for (var attempt = 0; attempt < DistillerDefaults.MaxAttempts; attempt++)
        {
            LLMProviderResponse response;
            try
            {
                response = await llm.Provider.ProcessAsync(BuildRequest(message, llm.ApiModelId, noteLanguage, briefingSentence), cancellationToken);
            }
            catch (Exception exception) when (LlmCallGuard.IsTransportFailure(exception, cancellationToken))
            {
                return await FailureOutcomeAsync(llm, inputTokens, outputTokens, cancellationToken);
            }

            inputTokens = TokenCount.Sum(inputTokens, response.Usage.InputTokens);
            outputTokens = TokenCount.Sum(outputTokens, response.Usage.OutputTokens, response.ReasoningTokens);

            if (!response.Success)
            {
                return await FailureOutcomeAsync(llm, inputTokens, outputTokens, cancellationToken);
            }

            if (DistilledNoteParser.TryParse(response.Content, out var note))
            {
                return new DistillOutcome(briefingSentence ? note : note! with { Briefing = null }, inputTokens, outputTokens);
            }
        }

        return new DistillOutcome(null, inputTokens, outputTokens);
    }

    private static async Task<DistillOutcome> FailureOutcomeAsync(
        ConfiguredLlm llm, int inputTokens, int outputTokens, CancellationToken cancellationToken)
    {
        var providerWorks = await LlmCallGuard.ProviderWorksAsync(llm, cancellationToken);
        return new DistillOutcome(null, inputTokens, outputTokens, ProviderUnavailable: !providerWorks);
    }

    private static LLMProviderRequest BuildRequest(SourceMessage message, string apiModelId, string noteLanguage, bool briefingSentence) => new()
    {
        SystemPrompt = message.ChatContext is null
            ? DistillerPrompt.SystemText(noteLanguage, briefingSentence)
            : ChatDistillerPrompt.SystemText(noteLanguage, briefingSentence),
        Message = message.ChatContext is null ? DistillerPrompt.UserText(message) : ChatDistillerPrompt.UserText(message),
        ModelId = apiModelId,
        Temperature = DistillerDefaults.Temperature,
        MaxTokens = DistillerDefaults.MaxOutputTokens,
        ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
    };
}
