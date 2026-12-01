// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The forward pass for one raw text. Order: pattern values (web address, mail, IBAN, AHV, card, phone, long digit run), then handles
/// and hosts of the dictionary, then names, longest phrase first on Unicode word boundaries with the folded keys of the dictionary.
/// A name word that is a token prefix in front of four digits is left alone, so it is neutralised like any foreign token. The text
/// between the replaced stretches is neutralised against token-shaped foreign text. Tokens are numbered in the order the stretches
/// appear in the text, never in the order they were found, so the same text always gives the same tokens. A genitive s stays after
/// the token. Only raw text may go through here: text that already carries this turn's tokens would be neutralised again.
/// @param text - The raw text on its way to the model
/// @param dictionary - The names, handles and hosts that are masked
/// @param map - The pseudonyms of this turn
/// </summary>

using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

public static partial class PseudonymTextPseudonymizer
{
    private const char GenitiveEnding = 's';
    private const string LiteralTrailingPunctuation = ".:,;/";
    private const char HandleMark = '@';

    public static string Pseudonymize(string? text, PseudonymDictionary dictionary, PseudonymMap map)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        var covered = new bool[text.Length];
        var replacements = new List<PseudonymReplacement>();
        foreach (var match in PseudonymPatterns.Find(text))
        {
            Add(replacements, covered, new PseudonymReplacement(match.Index, match.Length, match.Kind, null, 0));
        }

        FindLiterals(text, dictionary, replacements, covered);
        FindNames(text, dictionary, replacements, covered);
        replacements.Sort((left, right) => left.Index.CompareTo(right.Index));
        return Compose(text, replacements, map);
    }

    private static string Compose(string text, List<PseudonymReplacement> replacements, PseudonymMap map)
    {
        var builder = new StringBuilder(text.Length);
        var position = 0;
        foreach (var replacement in replacements)
        {
            builder.Append(PseudonymTokenNeutralizer.Neutralize(text[position..replacement.Index]));
            builder.Append(replacement.Entry is { } entry
                ? map.TokenFor(entry, replacement.PartNumber)
                : map.TokenFor(replacement.Kind!.Value, text.Substring(replacement.Index, replacement.Length)));
            position = replacement.Index + replacement.Length;
        }

        return builder.Append(PseudonymTokenNeutralizer.Neutralize(text[position..])).ToString();
    }

    private static void FindLiterals(string text, PseudonymDictionary dictionary, List<PseudonymReplacement> replacements, bool[] covered)
    {
        if (dictionary.LiteralCount == 0)
        {
            return;
        }

        foreach (Match run in LiteralRunPattern().Matches(text))
        {
            var length = run.Length;
            while (length > 0 && LiteralTrailingPunctuation.Contains(text[run.Index + length - 1]))
            {
                length--;
            }

            if (length == 0 || covered[run.Index])
            {
                continue;
            }

            var value = text.Substring(run.Index, length);
            if (dictionary.TryGetLiteral(value, out var entry))
            {
                Add(replacements, covered, new PseudonymReplacement(run.Index, length, null, entry, 0));
            }
            else if (value[0] == HandleMark && value.Length > 1 && dictionary.TryGetLiteral(value[1..], out entry))
            {
                Add(replacements, covered, new PseudonymReplacement(run.Index + 1, length - 1, null, entry, 0));
            }
        }
    }

    private static void FindNames(string text, PseudonymDictionary dictionary, List<PseudonymReplacement> replacements, bool[] covered)
    {
        if (dictionary.PhraseCount == 0)
        {
            return;
        }

        var words = PseudonymWords.Split(text);
        var folded = new string?[PseudonymWords.FoldModeCount][];
        for (var mode = 0; mode < folded.Length; mode++)
        {
            folded[mode] = new string?[words.Count];
        }

        var index = 0;
        while (index < words.Count)
        {
            var word = words[index];
            if (covered[word.Index] || covered[word.Index + word.Length - 1]
                || PseudonymTokenNeutralizer.IsTokenPrefixFollowedByDigits(text, word))
            {
                index++;
                continue;
            }

            var found = LongestPhrase(text, words, index, dictionary, folded, covered);
            if (found is null)
            {
                index++;
                continue;
            }

            var (phrase, wordCount, keptSuffix) = found.Value;
            var start = words[index].Index;
            var last = words[index + wordCount - 1];
            Add(replacements, covered, new PseudonymReplacement(start, last.Index + last.Length - keptSuffix - start, null, phrase.Entry, phrase.PartNumber));
            index += wordCount;
        }
    }

    private static (PseudonymPhrase Phrase, int WordCount, int KeptSuffix)? LongestPhrase(
        string text, IReadOnlyList<Match> words, int index, PseudonymDictionary dictionary, string?[][] folded, bool[] covered)
    {
        var maxWords = Math.Min(PseudonymDefaults.MaxPhraseWords, words.Count - index);
        for (var count = maxWords; count >= 1; count--)
        {
            if (count > 1 && covered[words[index + count - 1].Index])
            {
                continue;
            }

            for (var mode = 0; mode < PseudonymWords.FoldModeCount; mode++)
            {
                if (!dictionary.IsFirstWord(Folded(words, folded, mode, index)))
                {
                    continue;
                }

                var key = Key(text, words, folded, mode, index, count);
                if (key is not null && dictionary.TryGetPhrase(key, out var phrase) && CapitalOk(phrase, words[index]))
                {
                    return (phrase, count, 0);
                }
            }
        }

        var surface = words[index].Value;
        if (surface.Length > PseudonymDefaults.MinimumNameLetters && char.ToLowerInvariant(surface[^1]) == GenitiveEnding)
        {
            var stem = surface[..^1];
            for (var mode = 0; mode < PseudonymWords.FoldModeCount; mode++)
            {
                if (dictionary.TryGetPhrase(PseudonymWords.Fold(stem, mode), out var phrase) && CapitalOk(phrase, words[index]))
                {
                    return (phrase, 1, 1);
                }
            }
        }

        return null;
    }

    private static bool CapitalOk(PseudonymPhrase phrase, Match first) => !phrase.RequiresCapital || char.IsUpper(first.Value[0]);

    private static string Folded(IReadOnlyList<Match> words, string?[][] folded, int mode, int index) =>
        folded[mode][index] ??= PseudonymWords.Fold(words[index].Value, mode);

    private static string? Key(string text, IReadOnlyList<Match> words, string?[][] folded, int mode, int first, int count)
    {
        var builder = new StringBuilder();
        for (var i = first; i < first + count; i++)
        {
            if (i > first)
            {
                var previous = words[i - 1];
                var gap = PseudonymWords.GapMarker(text, previous.Index + previous.Length, words[i].Index);
                if (gap is null)
                {
                    return null;
                }

                builder.Append(gap.Value);
            }

            builder.Append(Folded(words, folded, mode, i));
        }

        return builder.ToString();
    }

    private static void Add(List<PseudonymReplacement> replacements, bool[] covered, PseudonymReplacement replacement)
    {
        for (var i = replacement.Index; i < replacement.Index + replacement.Length; i++)
        {
            if (covered[i])
            {
                return;
            }
        }

        for (var i = replacement.Index; i < replacement.Index + replacement.Length; i++)
        {
            covered[i] = true;
        }

        replacements.Add(replacement);
    }

    [GeneratedRegex(@"[\p{L}\p{N}@._:+\-/]+", RegexOptions.CultureInvariant)]
    private static partial Regex LiteralRunPattern();
}
