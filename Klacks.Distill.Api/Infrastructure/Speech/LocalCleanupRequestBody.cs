// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// The JSON body of one chat completion of the local cleanup service: thinking off (<c>chat_template_kwargs.enable_thinking</c>), no
/// streaming, the prompt cache of the server on (the system message is the same for every call), as it was measured.
/// </summary>
internal sealed record LocalCleanupRequestBody(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("messages")] IReadOnlyList<LocalCleanupMessage> Messages,
    [property: JsonPropertyName("temperature")] double Temperature,
    [property: JsonPropertyName("max_tokens")] int MaxTokens,
    [property: JsonPropertyName("stream")] bool Stream,
    [property: JsonPropertyName("cache_prompt")] bool CachePrompt,
    [property: JsonPropertyName("chat_template_kwargs")] LocalCleanupTemplateOptions TemplateOptions)
{
    public override string ToString() => nameof(LocalCleanupRequestBody);
}
