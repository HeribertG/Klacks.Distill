// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// What Distill accepts for speech input and how it talks to the local speech service. <see cref="WavMediaType"/> is the one content
/// type of the audio; <see cref="MaxAudioBytes"/> the largest audio body (refused before it is read); <see cref="Languages"/> the
/// languages of the spoken text (the UI languages). The audio must be PCM (format <see cref="WavFormatPcm"/>), <see cref="WavChannels"/>
/// channel, <see cref="WavBitsPerSample"/> bits. <see cref="MaxServiceAnswerBytes"/> caps what is read from the service,
/// <see cref="MaxTextLength"/> the text handed on; the service gets <see cref="TranscribeTimeoutSeconds"/> to transcribe and
/// <see cref="HealthTimeoutSeconds"/> to answer a health check; a Retry-After of the service is handed on for at most
/// <see cref="MaxRetryAfterSeconds"/>. <see cref="CorrectQueryKey"/> is the query key by which the assistant bar asks for the AI
/// correction of the text (the value <c>true</c>).
/// </summary>
public static class SpeechRules
{
    public const string WavMediaType = "audio/wav";
    public const int MaxAudioBytes = 10 * 1024 * 1024;
    public const int WavFormatPcm = 1;
    public const int WavChannels = 1;
    public const int WavBitsPerSample = 16;
    public const int MaxServiceAnswerBytes = 64 * 1024;
    public const int MaxTextLength = 4000;
    public const int TranscribeTimeoutSeconds = 60;
    public const int HealthTimeoutSeconds = 5;
    public const int MaxRetryAfterSeconds = 3600;
    public const string LanguagePattern = "^(de|en|fr|it)$";
    public const string LanguageQueryKey = "language";
    public const string CorrectQueryKey = "correct";

    public const string German = "de";

    public static IReadOnlyList<string> Languages { get; } = [German, "en", "fr", "it"];
}
