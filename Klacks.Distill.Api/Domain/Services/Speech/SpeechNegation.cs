// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Names the kind of negation a lower-case word is (<see cref="SpeechProtectedWords"/>): the stem for a word of a negating stem
/// ("keinen" is "kein"), the word itself for a listed negation, a fixed class for a contracted negation ("don't", "n'est"), or null
/// for every other word. Shared by both guards of the speech input, so they count negations the same way.
/// </summary>
public static class SpeechNegation
{
    /// <param name="token">A word in lower case</param>
    public static string? ClassOf(string token)
    {
        var stem = SpeechProtectedWords.NegationStems.FirstOrDefault(stem => token.StartsWith(stem, StringComparison.Ordinal));
        if (stem is not null)
        {
            return stem;
        }

        if (SpeechProtectedWords.Negations.Contains(token))
        {
            return token;
        }

        if (SpeechProtectedWords.Apostrophes.Any(apostrophe => token.EndsWith($"n{apostrophe}t", StringComparison.Ordinal)))
        {
            return SpeechProtectedWords.ContractedNegationSuffix;
        }

        return SpeechProtectedWords.Apostrophes.Any(apostrophe => token.StartsWith($"n{apostrophe}", StringComparison.Ordinal))
            ? SpeechProtectedWords.ContractedNegationPrefix
            : null;
    }
}
