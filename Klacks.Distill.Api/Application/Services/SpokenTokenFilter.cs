// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Replaces every pseudonym token in a text by one word, so the voice never reads "NAME null null null drei". It matches what the
/// pseudonymisation itself treats as a token: the seven prefixes in any letter case, up to three separators (white space, any dash
/// such as the neutralised hyphen U+2011, underscore, dot, colon, hash, slash), exactly four digits, an optional name part (separator
/// and one digit) and an optional possessive s. It is deliberately wider than the neutraliser, so a token the neutraliser made
/// unusable is not spoken either. Before matching, the text is folded: lone surrogates and every format character (zero-width space,
/// soft hyphen, joiners) are removed and the compatibility forms (full-width letters and digits) are normalised, so invisible or
/// look-alike characters cannot split a token; the folded text is what is spoken.
/// </summary>
/// <param name="text">The text a sentence is made of</param>
/// <param name="withheldWord">The word that takes the place of each token, in the language of the voice</param>
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Services;

public static partial class SpokenTokenFilter
{
    private const string SeparatorClass = @"[\s\p{Pd}_.:#/]";
    private const string Separators = SeparatorClass + "{0,3}";

    private const string TokenPattern =
        PseudonymTokenShape.BoundaryBefore + "(?:" + PseudonymTokenShape.PrefixAlternation + ")" + Separators
        + PseudonymTokenShape.DigitsPattern + @"(?!\d)(?:" + SeparatorClass + @"\d(?!\d))?(?:s(?![\p{L}\p{N}]))?";

    public static string Replace(string text, string withheldWord) => Token().Replace(Fold(text), withheldWord);

    private static string Fold(string text)
    {
        var folded = LoneSurrogate().Replace(text, string.Empty).Normalize(NormalizationForm.FormKC);
        return string.Concat(folded.Where(character => char.GetUnicodeCategory(character) != UnicodeCategory.Format));
    }

    [GeneratedRegex(@"[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]")]
    private static partial Regex LoneSurrogate();

    [GeneratedRegex(TokenPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Token();
}
