// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Reads the value of a German number word written as one token: cardinals up to the millions with their compounds
/// ("zweiundvierzig", "sechstausend", "eintausendzweihundert", "dreißig" and "dreissig") and ordinals ("dritten", "zwanzigste").
/// "eins" is 1, but an article ("ein", "eine" …) and a list word ("erstens") are never numbers.
/// </summary>
public static class GermanNumberWords
{
    /// <param name="token">A word in lower case</param>
    /// <returns>The value, or null when the word is no number word</returns>
    public static long? ValueOf(string token)
    {
        var word = token.Contains(SpeechCleanupWords.ThirtyStem, StringComparison.Ordinal)
            ? token.Replace(SpeechCleanupWords.DoubleS, SpeechCleanupWords.SharpS, StringComparison.Ordinal)
            : token;
        if (SpeechCleanupWords.Articles.Contains(word) || word.EndsWith(SpeechCleanupWords.ListWordEnding, StringComparison.Ordinal))
        {
            return null;
        }

        var cardinal = Cardinal(word);
        if (cardinal is not null)
        {
            return cardinal;
        }

        foreach (var ending in SpeechCleanupWords.OrdinalEndings)
        {
            if (!word.EndsWith(ending, StringComparison.Ordinal))
            {
                continue;
            }

            var stem = word[..^ending.Length];
            if (SpeechCleanupWords.IrregularOrdinalStems.TryGetValue(stem, out var irregular))
            {
                return irregular;
            }

            foreach (var suffix in new[] { SpeechCleanupWords.OrdinalStemLarge, SpeechCleanupWords.OrdinalStemSmall })
            {
                if (!stem.EndsWith(suffix, StringComparison.Ordinal))
                {
                    continue;
                }

                var value = Cardinal(stem[..^suffix.Length]);
                var large = string.Equals(suffix, SpeechCleanupWords.OrdinalStemLarge, StringComparison.Ordinal);
                if (value is not null && large == (value >= SpeechCleanupWords.OrdinalLargeFrom))
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static long? Cardinal(string word)
    {
        if (word.Length == 0)
        {
            return null;
        }

        foreach (var (multiplier, factor) in SpeechCleanupWords.Multipliers)
        {
            var at = word.IndexOf(multiplier, StringComparison.Ordinal);
            if (at < 0)
            {
                continue;
            }

            var left = word[..at];
            var right = word[(at + multiplier.Length)..];
            var leftValue = left.Length == 0 || SpeechCleanupWords.OneBeforeMultiplier.Contains(left) ? 1 : Cardinal(left);
            if (leftValue is null)
            {
                return null;
            }

            var rightValue = right.Length == 0 ? 0 : Cardinal(right);
            return rightValue is null ? null : leftValue * factor + rightValue;
        }

        return BelowHundred(word);
    }

    private static long? BelowHundred(string word)
    {
        if (SpeechCleanupWords.Units.TryGetValue(word, out var unit) && !SpeechCleanupWords.Articles.Contains(word))
        {
            return unit;
        }

        if (SpeechCleanupWords.Teens.TryGetValue(word, out var teen))
        {
            return teen;
        }

        if (SpeechCleanupWords.Tens.TryGetValue(word, out var ten))
        {
            return ten;
        }

        var join = word.IndexOf(SpeechCleanupWords.CompoundJoin, StringComparison.Ordinal);
        if (join < 0)
        {
            return null;
        }

        return SpeechCleanupWords.Units.TryGetValue(word[..join], out var ones)
            && SpeechCleanupWords.Tens.TryGetValue(word[(join + SpeechCleanupWords.CompoundJoin.Length)..], out var tens)
                ? ones + tens
                : null;
    }
}
