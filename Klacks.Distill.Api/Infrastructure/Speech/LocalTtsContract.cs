// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// The wire contract of the voice of the local speech service (Klacks.Stt): the routes below its address, the fields of a speech
/// request, the id of the voice model in the list of models, the error code of a missing model and how much of an error body is read.
/// </summary>
internal static class LocalTtsContract
{
    internal const string SpeechRoute = "v1/audio/speech";
    internal const string ModelsRoute = "v1/models";
    internal const string InputField = "input";
    internal const string VoiceField = "voice";
    internal const string LanguageField = "language";
    internal const string ModelId = SpeechModelIds.Voice;
    internal const string ModelNotInstalledCode = "model_not_installed";
    internal const string ErrorProperty = "error";
    internal const string CodeProperty = "code";
    internal const string DataProperty = "data";
    internal const string IdProperty = "id";
    internal const int MaxErrorBodyBytes = 1024;
}
