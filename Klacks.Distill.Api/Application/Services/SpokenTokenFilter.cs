// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Replaces every pseudonym token in a text by one word, so the voice never reads "NAME null null null drei". It matches what the
/// pseudonymisation itself treats as a token: the seven prefixes in any letter case, an optional separator (hyphen, underscore, space,
/// the neutralised hyphen U+2011), exactly four digits, an optional name part (separator and one digit) and an optional possessive s.
/// It is deliberately a little wider than the neutraliser, so a token the neutraliser made unusable is not spoken either.
/// </summary>
/// <param name="text">The text a sentence is made of</param>
/// <param name="withheldWord">The word that takes the place of each token, in the language of the voice</param>
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Services;

public static partial class SpokenTokenFilter
{
    private const string Separators = @"[-_ ‑]";

    private const string TokenPattern =
        PseudonymTokenShape.BoundaryBefore + "(?:" + PseudonymTokenShape.PrefixAlternation + ")" + Separators + "?"
        + PseudonymTokenShape.DigitsPattern + @"(?!\d)(?:" + Separators + @"\d(?!\d))?(?:s(?![\p{L}\p{N}]))?";

    public static string Replace(string text, string withheldWord) => Token().Replace(text, withheldWord);

    [GeneratedRegex(TokenPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Token();
}
