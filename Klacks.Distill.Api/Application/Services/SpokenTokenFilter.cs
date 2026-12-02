// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Replaces every pseudonym token in a text by one word, so the voice never reads "NAME null null null drei". It matches what the
/// pseudonymisation itself treats as a token: the seven prefixes in any letter case, up to three separators (anything that is no
/// letter and no digit), exactly four digits, an optional name part (separator and one digit) and an optional possessive s. It is
/// deliberately wider than the neutraliser, so a token the neutraliser made unusable is not spoken either. As defence in depth for a
/// token that a sentence cut separated, a text that starts with the zero-padded number of a token (a zero and three digits, like
/// 0001, with the optional name part) is replaced too; a prefix word alone ("IBAN") and years or ordinary numbers are never touched. The text is matched on a skeleton: lone surrogates, every format character (zero-width space, soft hyphen,
/// joiners, tag characters, also outside the basic plane), combining marks and invisible fillers are left out, the compatibility forms
/// (full-width letters and digits) are normalised and look-alike letters of the prefixes (Greek, Cyrillic, dotted i, small capitals)
/// are read as the Latin letter. The spoken text keeps its own letters and accents; only the token (with what hides inside it) is
/// replaced.
/// </summary>
/// <param name="text">The text a sentence is made of</param>
/// <param name="withheldWord">The word that takes the place of each token, in the language of the voice</param>
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Services;

public static partial class SpokenTokenFilter
{
    private const string AnySeparator = @"[^\p{L}\p{N}]";
    private const string NamePartSeparator = @"[\s\p{Pd}_.:#/]";
    private const string Separators = AnySeparator + "{0,3}";
    private const string Prefix = "(?:" + PseudonymTokenShape.PrefixAlternation + ")";

    private const string DigitsEnd = @"(?!\d)(?:" + NamePartSeparator + @"\d(?!\d))?(?:s(?![\p{L}\p{N}]))?";
    private const string Digits = PseudonymTokenShape.DigitsPattern + DigitsEnd;
    private const string PaddedDigits = @"0\d{3}" + DigitsEnd;

    private const string TokenPattern =
        PseudonymTokenShape.BoundaryBefore + Prefix + Separators + Digits
        + @"|\A" + Separators + PaddedDigits;

    private static readonly IReadOnlyDictionary<char, char> Confusables = BuildConfusables();

    public static string Replace(string text, string withheldWord)
    {
        var clean = Clean(text);
        var skeleton = new StringBuilder(clean.Length);
        var starts = new List<int>(clean.Length);
        var ends = new List<int>(clean.Length);
        var index = 0;
        foreach (var rune in clean.EnumerateRunes())
        {
            var next = index + rune.Utf16SequenceLength;
            foreach (var letter in SkeletonOf(rune))
            {
                skeleton.Append(letter);
                starts.Add(index);
                ends.Add(next);
            }

            index = next;
        }

        var result = new StringBuilder(clean.Length);
        var copied = 0;
        foreach (var match in Token().EnumerateMatches(skeleton.ToString()))
        {
            var from = starts[match.Index];
            result.Append(clean, copied, from - copied).Append(withheldWord);
            copied = ends[match.Index + match.Length - 1];
        }

        return result.Append(clean, copied, clean.Length - copied).ToString();
    }

    private static string Clean(string text)
    {
        var folded = LoneSurrogate().Replace(text, string.Empty).Normalize(NormalizationForm.FormKC);
        var builder = new StringBuilder(folded.Length);
        foreach (var rune in folded.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format)
            {
                builder.Append(rune.ToString());
            }
        }

        return builder.ToString();
    }

    private static IEnumerable<char> SkeletonOf(Rune rune)
    {
        if (rune.IsAscii)
        {
            return [(char)rune.Value];
        }

        var letters = new List<char>();
        foreach (var part in rune.ToString().Normalize(NormalizationForm.FormKD).EnumerateRunes())
        {
            if (IsInvisible(part))
            {
                continue;
            }

            foreach (var character in part.ToString())
            {
                letters.Add(Confusables.GetValueOrDefault(character, character));
            }
        }

        return letters;
    }

    private static bool IsInvisible(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format
        || (rune.IsBmp && SpokenTokenConfusables.Ignorable.Contains((char)rune.Value));

    private static Dictionary<char, char> BuildConfusables()
    {
        var map = new Dictionary<char, char>();
        for (var index = 0; index + 1 < SpokenTokenConfusables.Pairs.Length; index += SpokenTokenConfusables.PairWidth)
        {
            map[SpokenTokenConfusables.Pairs[index]] = SpokenTokenConfusables.Pairs[index + 1];
        }

        return map;
    }

    [GeneratedRegex(@"[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]")]
    private static partial Regex LoneSurrogate();

    [GeneratedRegex(TokenPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Token();
}
