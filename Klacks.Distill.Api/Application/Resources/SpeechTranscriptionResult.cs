// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The outcome of one transcription: the text, or the kind of failure (never both).
/// </summary>
/// <param name="Text">The transcribed text; null on a failure</param>
/// <param name="Failure">The kind of failure; null on success</param>
/// <param name="RetryAfterSeconds">With <see cref="SpeechFailureKind.Busy"/>: how long the service asked to wait, at most one hour;
/// null when it named none</param>
public sealed record SpeechTranscriptionResult(string? Text, SpeechFailureKind? Failure, int? RetryAfterSeconds)
{
    public static SpeechTranscriptionResult Transcribed(string text) => new(text, null, null);

    public static SpeechTranscriptionResult Failed(SpeechFailureKind kind, int? retryAfterSeconds = null) => new(null, kind, retryAfterSeconds);
}
