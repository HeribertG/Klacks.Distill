// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services.Assistant.Providers;

public class LLMProviderResponse
{
    public string Content { get; set; } = string.Empty;
    public List<LLMFunctionCall> FunctionCalls { get; set; } = new();
    public LLMUsage Usage { get; set; } = new();
    public bool Success { get; set; } = true;
    /// <summary>
    /// Failure text for the caller. It can carry the provider's own error message, which may echo request content,
    /// so the value must not be logged, stored or returned to a client.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// True when the model wrote reasoning but no content and no tool call. Content is empty in that
    /// case: reasoning is never surfaced as the answer. Proves the model answered (reasoning only), which
    /// the pre-flight ping accepts as reachable.
    /// </summary>
    public bool ReasoningWithoutContent { get; set; }

    /// <summary>
    /// True when the provider stopped because the output-token limit was reached, so the content may be
    /// empty or cut off. Set by providers that report a finish reason; false otherwise.
    /// </summary>
    public bool OutputTruncated { get; set; }

    /// <summary>
    /// Tokens the model spent on internal reasoning, when the provider reports them; 0 otherwise.
    /// </summary>
    public int ReasoningTokens { get; set; }
}