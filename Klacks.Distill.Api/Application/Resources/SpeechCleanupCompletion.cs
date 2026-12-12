// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of the local cleanup service.
/// </summary>
/// <param name="Content">The cleaned text; null when the service failed, refused, cut the answer off, only thought, or sent no text</param>
/// <param name="InputTokens">The prompt tokens the service reported; 0 when it reported none</param>
/// <param name="OutputTokens">The completion tokens the service reported; 0 when it reported none</param>
public sealed record SpeechCleanupCompletion(string? Content, int InputTokens, int OutputTokens)
{
    public static SpeechCleanupCompletion Failed { get; } = new(null, 0, 0);

    public override string ToString() => nameof(SpeechCleanupCompletion);
}
