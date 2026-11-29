// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Id substrings of provider models that are not chat models (embeddings, speech, image, moderation, realtime, OCR, search preview,
/// Responses-API-only, deep-research and legacy completion models; taken over from the reference implementation). The model update neither tests nor
/// stores such a model, so it spends no budget on a call that would predictably fail. Case-insensitive substring match; a false positive
/// only keeps a new model out of the update (it can still be added by hand), it never disables a model that is stored.
/// </summary>
public static class NonChatModelPatterns
{
    private static readonly string[] ExcludedSubstrings =
    [
        "embed", "whisper", "transcribe", "tts", "audio", "dall-e", "image", "moderation", "realtime", "davinci", "babbage",
        "gpt-3.5-turbo-instruct", "search-preview", "-ocr", "labs-", "orpheus", "o1-pro", "o3-pro", "deep-research",
    ];

    public static bool IsLikelyNonChatModel(string? apiModelId) =>
        !string.IsNullOrWhiteSpace(apiModelId)
        && ExcludedSubstrings.Any(pattern => apiModelId.Contains(pattern, StringComparison.OrdinalIgnoreCase));
}
