// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Decides whether a correction the model wrote may replace the recognised text. It is refused when it is empty, when its length moved
/// by more than <see cref="SpeechCorrectionLimits.MaxLengthChangeShare"/> (plus <see cref="SpeechCorrectionLimits.LengthSlackChars"/>),
/// when more words changed (word-level edit distance, letter case ignored) than <see cref="SpeechCorrectionLimits.MaxChangedWordShare"/>
/// of the recognised words, at least <see cref="SpeechCorrectionLimits.MinChangedWords"/>, or when more characters changed than
/// <see cref="SpeechCorrectionLimits.MaxChangedCharShare"/> of the text, at least <see cref="SpeechCorrectionLimits.MinChangedChars"/>.
/// A short text (at most <see cref="SpeechCorrectionLimits.ShortTextMaxWords"/> words or <see cref="SpeechCorrectionLimits.ShortTextMaxChars"/>
/// characters) may only change letter case and punctuation, so a one-word answer or command ("ja", "stopp") is never flipped. A model
/// that answered, added or left out a sentence, or rewrote a command into another one, is caught by these bounds; a misheard name in a
/// longer text is a small change of characters and passes. Whatever the bounds allow, a correction is also refused when the count of
/// negation words (<see cref="SpeechProtectedWords"/>) changed, or when the numbers written in digits are not exactly the same in the same order, so a
/// dropped or added "nicht" and a 15 that became 50 never pass.
/// </summary>
public static class SpeechCorrectionGuard
{
    /// <param name="recognised">The text after the name list</param>
    /// <param name="corrected">The cleaned answer of the model</param>
    public static bool Accept(string recognised, string corrected)
    {
        if (string.IsNullOrWhiteSpace(corrected))
        {
            return false;
        }

        var recognisedTokens = Tokens(recognised);
        var correctedTokens = Tokens(corrected);
        if (!NegationAnchors(recognisedTokens).SequenceEqual(NegationAnchors(correctedTokens), StringComparer.Ordinal)
            || !Numbers(recognisedTokens).SequenceEqual(Numbers(correctedTokens), StringComparer.Ordinal))
        {
            return false;
        }

        var slack = recognised.Length * SpeechCorrectionLimits.MaxLengthChangeShare + SpeechCorrectionLimits.LengthSlackChars;
        if (Math.Abs(corrected.Length - recognised.Length) > slack)
        {
            return false;
        }

        var before = Words(recognised);
        var after = Words(corrected);
        if (before.Length <= SpeechCorrectionLimits.ShortTextMaxWords || recognised.Length <= SpeechCorrectionLimits.ShortTextMaxChars)
        {
            return string.Equals(LettersAndDigits(recognised), LettersAndDigits(corrected), StringComparison.Ordinal);
        }

        var allowedWords = Math.Max(
            SpeechCorrectionLimits.MinChangedWords, (int)Math.Ceiling(before.Length * SpeechCorrectionLimits.MaxChangedWordShare));
        var allowedChars = Math.Max(
            SpeechCorrectionLimits.MinChangedChars, (int)Math.Ceiling(recognised.Length * SpeechCorrectionLimits.MaxChangedCharShare));
        return Distance(before, after, StringComparer.OrdinalIgnoreCase) <= allowedWords
            && Distance(recognised.ToUpperInvariant().ToCharArray(), corrected.ToUpperInvariant().ToCharArray(), EqualityComparer<char>.Default)
                <= allowedChars;
    }

    private static List<string> NegationAnchors(List<string> tokens)
    {
        var anchors = new List<string>();
        for (var index = 0; index < tokens.Count; index++)
        {
            var negation = NegationClass(tokens[index]);
            if (negation is not null)
            {
                var before = index > 0 ? tokens[index - 1] : string.Empty;
                anchors.Add($"{before} {negation}");
            }
        }

        return anchors;
    }

    private static string? NegationClass(string token)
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

    private static List<string> Numbers(List<string> tokens) =>
        tokens
            .Where(token => token.Any(char.IsDigit))
            .Select(token => (SpeechProtectedWords.NumberSigns.Contains(token[0]) ? token[..1] : string.Empty)
                + string.Concat(token.Where(char.IsDigit)))
            .ToList();

    private static List<string> Tokens(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            var partOfWord = char.IsLetterOrDigit(character)
                || (SpeechProtectedWords.Apostrophes.Contains(character) && current.Length > 0)
                || (SpeechProtectedWords.NumberSigns.Contains(character) && current.Length == 0
                    && index + 1 < text.Length && char.IsDigit(text[index + 1]));
            if (partOfWord)
            {
                current.Append(character);
                continue;
            }

            Flush(tokens, current);
        }

        Flush(tokens, current);
        return tokens;
    }

    private static void Flush(List<string> tokens, StringBuilder current)
    {
        var token = current.ToString().TrimEnd(SpeechProtectedWords.Apostrophes).ToLowerInvariant();
        if (token.Length > 0)
        {
            tokens.Add(token);
        }

        current.Clear();
    }

    private static string LettersAndDigits(string text) =>
        string.Concat(text.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private static string[] Words(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static int Distance<T>(T[] before, T[] after, IEqualityComparer<T> comparer)
    {
        var previous = Enumerable.Range(0, after.Length + 1).ToArray();
        var current = new int[after.Length + 1];
        for (var row = 1; row <= before.Length; row++)
        {
            current[0] = row;
            for (var column = 1; column <= after.Length; column++)
            {
                var same = comparer.Equals(before[row - 1], after[column - 1]);
                current[column] = Math.Min(
                    Math.Min(previous[column] + 1, current[column - 1] + 1),
                    previous[column - 1] + (same ? 0 : 1));
            }

            (previous, current) = (current, previous);
        }

        return previous[after.Length];
    }
}
