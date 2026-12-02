// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Talks to the voice of the owner's local speech service (Klacks.Stt). Never throws for a failure of the service or the network; the
/// failure is part of the result. Never keeps, stores or logs the text or the audio.
/// </summary>
public interface ILocalTtsClient
{
    /// <summary>
    /// Sends one sentence to <c>v1/audio/speech</c> below the service address and reads the audio of the answer.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <param name="apiKey">The access key sent as a bearer token; null sends none</param>
    /// <param name="text">The prepared sentence to speak</param>
    /// <param name="voice">One of the voice ids the service knows</param>
    /// <param name="language">The language of the text, a two-letter code</param>
    Task<SpeechSynthesisResult> SynthesizeAsync(
        string serviceUrl, string? apiKey, string text, string voice, string language, CancellationToken cancellationToken);

    /// <summary>
    /// Asks <c>v1/models</c> below the service address whether the voice model is installed.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <param name="apiKey">The access key sent as a bearer token; null sends none</param>
    /// <returns>Null when the voice is installed; <see cref="SpeechFailureKind.VoiceNotInstalled"/> when the service lists no voice;
    /// otherwise <see cref="SpeechFailureKind.Unreachable"/>, <see cref="SpeechFailureKind.Refused"/> or
    /// <see cref="SpeechFailureKind.BadAnswer"/></returns>
    Task<SpeechFailureKind?> CheckVoiceInstalledAsync(string serviceUrl, string? apiKey, CancellationToken cancellationToken);
}
