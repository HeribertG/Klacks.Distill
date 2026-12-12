// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One call of the local cleanup service: an OpenAI-compatible chat completion without thinking.
/// </summary>
/// <param name="Model">The configured model name</param>
/// <param name="SystemText">The system message (instruction, language line, dictionary line)</param>
/// <param name="UserText">The user message: the transcript inside transcript tags</param>
/// <param name="MaxTokens">The most output tokens</param>
/// <param name="Temperature">The sampling temperature</param>
public sealed record SpeechCleanupRequest(string Model, string SystemText, string UserText, int MaxTokens, double Temperature)
{
    public override string ToString() => nameof(SpeechCleanupRequest);
}
