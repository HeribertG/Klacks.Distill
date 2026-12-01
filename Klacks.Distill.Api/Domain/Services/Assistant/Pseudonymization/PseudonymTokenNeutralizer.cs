// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Makes token-shaped foreign text unusable as a token: every prefix of the token grammar followed by a separator (hyphen, underscore,
/// space, the neutralised hyphen or nothing) and exactly four digits gets the neutralised separator (U+2011) in place of whatever
/// stood between prefix and digits, whatever the letter case. The restorer accepts only the ASCII hyphen, so text that came from a
/// note or a mail can never be turned into a real value on the way back. Idempotent: text that is already neutralised stays as it is.
/// </summary>

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

public static partial class PseudonymTokenNeutralizer
{
    private const string TokenShapePattern =
        PseudonymTokenShape.BoundaryBefore + "(?<prefix>" + PseudonymTokenShape.PrefixAlternation + ")[-_ ‑]?(?<digits>"
        + PseudonymTokenShape.DigitsPattern + @")(?!\d)";

    public static string Neutralize(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        return TokenShape().Replace(
            text,
            match => match.Groups["prefix"].Value + PseudonymDefaults.NeutralisedSeparator + match.Groups["digits"].Value);
    }

    internal static bool IsTokenPrefixFollowedByDigits(string text, Match word) =>
        PseudonymDefaults.AllPrefixes.Contains(word.Value, StringComparer.OrdinalIgnoreCase)
        && DigitsAfterPrefix().IsMatch(text, word.Index + word.Length);

    [GeneratedRegex(TokenShapePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TokenShape();

    [GeneratedRegex(@"\G[-_ ‑]?" + PseudonymTokenShape.DigitsPattern + @"(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DigitsAfterPrefix();
}
