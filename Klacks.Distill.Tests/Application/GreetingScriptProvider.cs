// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A non-streaming provider double for the start greeting: every call is answered by the function it was built with, and a copy of
/// the request is kept (the message, the system prompt, the thinking budget, the output limit, the temperature and the stream flag).
/// </summary>
/// <param name="answer">Answers a call; may throw or wait for the cancellation token</param>
internal sealed class GreetingScriptProvider(Func<LLMProviderRequest, CancellationToken, Task<LLMProviderResponse>> answer) : ILLMProvider
{
    internal List<GreetingRecordedRequest> Requests { get; } = [];

    public string ProviderId => "greeting-script";

    public string ProviderName => "greeting-script";

    public bool IsEnabled => true;

    internal static GreetingScriptProvider Says(string content, int inputTokens = 0, int outputTokens = 0) =>
        new((_, _) => Task.FromResult(new LLMProviderResponse
        {
            Content = content,
            Usage = new LLMUsage { InputTokens = inputTokens, OutputTokens = outputTokens },
        }));

    public void Configure(Klacks.Distill.Api.Domain.Models.Assistant.LLMProvider providerConfig)
    {
    }

    public Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(new GreetingRecordedRequest(
            request.Message, request.SystemPrompt, request.ThinkingBudgetTokens, request.MaxTokens, request.Temperature, request.Stream,
            request.ConversationHistory.Count, request.AvailableFunctions.Count));
        return answer(request, cancellationToken);
    }

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);
}
