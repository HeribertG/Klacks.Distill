// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// The wire contract of the local cleanup service (llama.cpp <c>llama-server</c>, OpenAI-compatible): the routes below its address,
/// the members of a chat completion request and of its answer, and the one finish reason that counts as a complete answer.
/// </summary>
internal static class LocalCleanupContract
{
    internal const string HttpClientName = "local-cleanup";
    internal const string CompletionsRoute = "v1/chat/completions";
    internal const string HealthRoute = "health";
    internal const string SystemRole = "system";
    internal const string UserRole = "user";
    internal const string ChoicesProperty = "choices";
    internal const string MessageProperty = "message";
    internal const string ContentProperty = "content";
    internal const string FinishReasonProperty = "finish_reason";
    internal const string CompleteFinishReason = "stop";
    internal const string UsageProperty = "usage";
    internal const string PromptTokensProperty = "prompt_tokens";
    internal const string CompletionTokensProperty = "completion_tokens";
}
