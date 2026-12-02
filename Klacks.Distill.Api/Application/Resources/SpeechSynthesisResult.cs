// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The outcome of one spoken sentence: the audio, the kind of failure, or neither when there was nothing speakable (never both).
/// </summary>
/// <param name="Wav">The audio, a checked WAV file; null on a failure and when there was nothing to speak</param>
/// <param name="Failure">The kind of failure; null on success and when there was nothing to speak</param>
/// <param name="RetryAfterSeconds">With <see cref="SpeechFailureKind.Busy"/>: how long the service asked to wait, at most one hour;
/// null when it named none</param>
/// <param name="TextTooLong">The text was within the limit as sent but too long once prepared for the voice; nothing was sent</param>
public sealed record SpeechSynthesisResult(byte[]? Wav, SpeechFailureKind? Failure, int? RetryAfterSeconds, bool TextTooLong = false)
{
    public static SpeechSynthesisResult Synthesized(byte[] wav) => new(wav, null, null);

    public static SpeechSynthesisResult Failed(SpeechFailureKind kind, int? retryAfterSeconds = null) => new(null, kind, retryAfterSeconds);

    public static SpeechSynthesisResult NothingToSpeak() => new(null, null, null);

    public static SpeechSynthesisResult TooLong() => new(null, null, null, true);

    public override string ToString() => $"{nameof(SpeechSynthesisResult)} {{ Failure = {Failure}, HasAudio = {Wav is not null} }}";
}
