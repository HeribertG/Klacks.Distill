// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// The wire contract of the local speech service (Klacks.Stt): the routes below its address (the route of a model installation is
/// the prefix followed by the model id), the multipart fields of a transcription
/// request, the property of the answer that holds the text.
/// </summary>
internal static class LocalSttContract
{
    internal const string HttpClientName = "local-stt";
    internal const string TranscriptionsRoute = "v1/audio/transcriptions";
    internal const string HealthRoute = "health";
    internal const string ModelInstallRoutePrefix = "v1/models/";
    internal const string FileField = "file";
    internal const string FileName = "audio.wav";
    internal const string LanguageField = "language";
    internal const string TextProperty = "text";
}
