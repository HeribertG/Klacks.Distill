// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Talks to the owner's local speech service (Klacks.Stt). Never throws for a failure of the service or the network; the failure is
/// part of the result. Never keeps, stores or logs the audio.
/// </summary>
public interface ILocalSttClient
{
    /// <summary>
    /// Sends the audio to <c>v1/audio/transcriptions</c> below the service address and reads the text of the answer.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <param name="apiKey">The access key sent as a bearer token; null sends none</param>
    /// <param name="wav">The audio, a checked WAV file</param>
    /// <param name="language">The language of the speech, a two-letter code</param>
    Task<SpeechTranscriptionResult> TranscribeAsync(
        string serviceUrl, string? apiKey, byte[] wav, string language, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the <c>health</c> route below the service address, without any key.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <returns>Null when the service answered success; otherwise <see cref="SpeechFailureKind.Unreachable"/> (no answer) or
    /// <see cref="SpeechFailureKind.Refused"/> (any other answer)</returns>
    Task<SpeechFailureKind?> CheckHealthAsync(string serviceUrl, CancellationToken cancellationToken);
}
