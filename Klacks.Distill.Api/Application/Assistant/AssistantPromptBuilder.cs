// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Builds the provider request of one round of an assistant turn: the fixed system prompt, a volatile part that holds Distill's own
/// date line and, for a turn that has one, a context written by Distill (never owner, note or model text), the already masked history and last message, the skills offered
/// (none in the last round), the output limit, and a hook that receives the usage the stream reports. No stop sequence, tool choice or
/// image is ever set. Also counts the characters a request carries, for the budget estimate.
/// @param apiModelId - The provider-side model id
/// @param today - The installation's day, named to the model
/// @param history - The masked messages before the last one
/// @param message - The masked last message: the owner's question or the framed results of the last round
/// @param functions - The skills offered in this round
/// @param onUsage - Receives the usage the stream reports
/// @param turnContext - A text written by Distill for this turn (the brief of a setup-help turn), appended to the volatile part
/// </summary>

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Application.Assistant;

internal static class AssistantPromptBuilder
{
    internal static LLMProviderRequest Build(
        string apiModelId,
        DateOnly today,
        IReadOnlyList<LLMMessage> history,
        string message,
        IReadOnlyList<LLMFunction> functions,
        Action<LLMUsage> onUsage,
        string? turnContext = null) => new()
    {
        ModelId = apiModelId,
        SystemPrompt = AssistantSystemPrompt.Text,
        VolatileSystemPrompt = string.Format(
                CultureInfo.InvariantCulture, AssistantSystemPrompt.TodayFormat, today.ToString(AssistantSkillConstants.IsoDateFormat, CultureInfo.InvariantCulture))
            + (turnContext is null ? string.Empty : SetupHelpBrief.Separator + turnContext),
        Message = message,
        ConversationHistory = [.. history],
        AvailableFunctions = [.. functions],
        Temperature = AssistantDefaults.Temperature,
        MaxTokens = AssistantDefaults.MaxOutputTokens,
        Stream = true,
        OnStreamUsage = onUsage,
    };

    internal static int CountChars(LLMProviderRequest request, int functionChars) =>
        request.SystemPrompt.Length
        + (request.VolatileSystemPrompt?.Length ?? 0)
        + request.Message.Length
        + request.ConversationHistory.Sum(message => message.Content.Length)
        + functionChars;
}
