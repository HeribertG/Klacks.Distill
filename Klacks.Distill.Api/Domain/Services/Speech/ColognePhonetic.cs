// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// The Cologne phonetics ("Kölner Phonetik") of a German word: a code of digits that is the same for words that sound alike
/// ("Klaxi" and "Klacksy" are both 4548). Umlauts count as their base vowel and "ß" as "s"; letters outside a–z are left out. Used
/// by the cleanup guard to tell whether a term of the name list may stand for a recognised word. Also the distance of two codes.
/// </summary>
public static class ColognePhonetic
{
    private const string Vowels = "aeijouy";
    private const string SibilantsAfterDental = "csz";
    private const string HardAfterInitialC = "ahkloqrux";
    private const string HardAfterC = "ahkoqux";
    private const string SoftBeforeC = "sz";
    private const string HardBeforeX = "ckq";
    private const char VowelCode = '0';
    private const string XCode = "48";

    /// <param name="word">A word</param>
    public static string Encode(string word)
    {
        var letters = new StringBuilder();
        foreach (var character in word.ToLowerInvariant())
        {
            var mapped = character switch
            {
                'ä' => 'a',
                'ö' => 'o',
                'ü' => 'u',
                'ß' => 's',
                _ => character,
            };
            if (char.IsLetter(mapped))
            {
                letters.Append(mapped);
            }
        }

        var text = letters.ToString();
        var raw = new StringBuilder();
        for (var index = 0; index < text.Length; index++)
        {
            var previous = index > 0 ? text[index - 1] : (char?)null;
            var next = index + 1 < text.Length ? text[index + 1] : (char?)null;
            raw.Append(CodeOf(text[index], previous, next, index == 0));
        }

        var collapsed = new StringBuilder();
        foreach (var digit in raw.ToString())
        {
            if (collapsed.Length == 0 || collapsed[^1] != digit)
            {
                collapsed.Append(digit);
            }
        }

        return collapsed.Length == 0 ? string.Empty : collapsed[0] + collapsed.ToString(1, collapsed.Length - 1).Replace(VowelCode.ToString(), string.Empty);
    }

    /// <summary>The edit distance of two codes.</summary>
    public static int Distance(string first, string second)
    {
        var previous = Enumerable.Range(0, second.Length + 1).ToArray();
        for (var row = 1; row <= first.Length; row++)
        {
            var current = new int[second.Length + 1];
            current[0] = row;
            for (var column = 1; column <= second.Length; column++)
            {
                current[column] = Math.Min(
                    Math.Min(previous[column] + 1, current[column - 1] + 1),
                    previous[column - 1] + (first[row - 1] == second[column - 1] ? 0 : 1));
            }

            previous = current;
        }

        return previous[second.Length];
    }

    private static string CodeOf(char letter, char? previous, char? next, bool first) => letter switch
    {
        _ when Vowels.Contains(letter) => VowelCode.ToString(),
        'h' => string.Empty,
        'b' => "1",
        'p' => next == 'h' ? "3" : "1",
        'd' or 't' => next is { } after && SibilantsAfterDental.Contains(after) ? "8" : "2",
        'f' or 'v' or 'w' => "3",
        'g' or 'k' or 'q' => "4",
        'c' when first => next is { } after && HardAfterInitialC.Contains(after) ? "4" : "8",
        'c' => (previous is { } before && SoftBeforeC.Contains(before)) || next is not { } following || !HardAfterC.Contains(following)
            ? "8"
            : "4",
        'x' => previous is { } before && HardBeforeX.Contains(before) ? "8" : XCode,
        'l' => "5",
        'm' or 'n' => "6",
        'r' => "7",
        's' or 'z' => "8",
        _ => string.Empty,
    };
}
