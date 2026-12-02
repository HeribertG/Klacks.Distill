// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Makes one sentence of an answer ready for the voice: markdown out (<see cref="TtsTextSanitizer"/>), the markers a sentence cut left
/// unpaired out, every pseudonym token replaced by the withheld word of the language (<see cref="SpokenTokenFilter"/>), format
/// characters out (<see cref="TextSanitizer.RemoveFormatCharacters"/>), trimmed, and the token filter once more as the very last step,
/// so no cleaning step can leave or create a token. The length is not checked here: the route checks the input, the handler the
/// prepared text.
/// </summary>
/// <param name="raw">One sentence as the page shows it</param>
/// <param name="language">The language of the voice; a language without a withheld word uses the English one</param>
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

public static partial class SpokenTextPreparer
{
    private const string FallbackLanguage = "en";

    public static string? Prepare(string raw, string language)
    {
        var withheld = SpeechSynthesisRules.WithheldWord.GetValueOrDefault(language, SpeechSynthesisRules.WithheldWord[FallbackLanguage]);
        var text = TtsTextSanitizer.Sanitize(raw);
        text = StrayMarker().Replace(text, string.Empty);
        text = SpokenTokenFilter.Replace(text, withheld);
        text = TextSanitizer.RemoveFormatCharacters(text).Trim();
        text = SpokenTokenFilter.Replace(text, withheld).Trim();
        return text.Length == 0 ? null : text;
    }

    [GeneratedRegex(@"[*`]+|__+|^[ \t]*#+[ \t]*", RegexOptions.Multiline)]
    private static partial Regex StrayMarker();
}
