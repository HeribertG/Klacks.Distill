// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// What Distill accepts for spoken replies and how it talks to the voice of the local speech service. One request speaks one
/// sentence of at most <see cref="MaxTextChars"/> characters (the size of the service's own chunks), checked on the text as sent; the prepared text
/// (folded characters can multiply, a replaced token can be longer than the token) is checked once more against
/// <see cref="MaxPreparedChars"/>; the body is at most
/// <see cref="MaxBodyBytes"/>. The answer is read up to <see cref="MaxAudioBytes"/>; the service gets
/// <see cref="SynthesizeTimeoutSeconds"/> to speak and <see cref="ModelsTimeoutSeconds"/> to list its models (the answer read up to
/// <see cref="MaxModelsAnswerBytes"/>). <see cref="WithheldWord"/> replaces a pseudonym token that is still in the text, per language.
/// </summary>
public static class SpeechSynthesisRules
{
    public const int MaxTextChars = 400;
    public const int MaxPreparedChars = 800;
    public const int MaxBodyBytes = 4 * 1024;
    public const int MaxAudioBytes = 4 * 1024 * 1024;
    public const int SynthesizeTimeoutSeconds = 45;
    public const int ModelsTimeoutSeconds = 5;
    public const int MaxModelsAnswerBytes = 16 * 1024;

    public static IReadOnlyDictionary<string, string> WithheldWord { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["de"] = "unbekannt",
        ["en"] = "unknown",
        ["fr"] = "inconnu",
        ["it"] = "sconosciuto",
    };
}
