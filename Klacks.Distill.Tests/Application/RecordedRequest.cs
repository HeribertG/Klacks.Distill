// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A copy of what one request to the model carried, taken at the moment it was made (the turn service keeps changing its own lists).
/// </summary>
/// <param name="ModelId">The model id of the request</param>
/// <param name="SystemPrompt">The stable system prompt</param>
/// <param name="VolatileSystemPrompt">The volatile part of the system prompt</param>
/// <param name="Message">The last user message</param>
/// <param name="History">Role and content of every message before it</param>
/// <param name="FunctionNames">The names of the skills offered</param>
/// <param name="MaxTokens">The output limit of the call</param>
internal sealed record RecordedRequest(
    string ModelId,
    string SystemPrompt,
    string? VolatileSystemPrompt,
    string Message,
    IReadOnlyList<(string Role, string Content)> History,
    IReadOnlyList<string> FunctionNames,
    int MaxTokens)
{
    internal string AllText =>
        string.Join('\n', [SystemPrompt, VolatileSystemPrompt ?? string.Empty, Message, .. History.Select(entry => entry.Content)]);

    internal static RecordedRequest Copy(LLMProviderRequest request) => new(
        request.ModelId,
        request.SystemPrompt,
        request.VolatileSystemPrompt,
        request.Message,
        request.ConversationHistory.Select(message => (message.Role, message.Content)).ToList(),
        request.AvailableFunctions.Select(function => function.Name).ToList(),
        request.MaxTokens);
}
