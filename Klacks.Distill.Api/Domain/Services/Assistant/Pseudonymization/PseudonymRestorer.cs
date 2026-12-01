// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The return path of the pseudonymisation for text: puts the real values back into what the model wrote. Only the canonical token is
/// accepted (capital prefix, ASCII hyphen, exactly four digits, an optional hyphen with one digit, and for a name an optional lower-case
/// s that stays after the restored name), and only when this turn's map minted it. A canonical token the map does not know stays in the
/// text and is counted, so the caller can refuse a tool call that carries one. A token next to a letter or digit is no token.
/// @param text - What the model wrote
/// @param map - The pseudonyms of this turn
/// @param unknownCount - The number of canonical tokens the map does not know
/// </summary>

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

public static partial class PseudonymRestorer
{
    private const string TokenPattern =
        PseudonymTokenShape.BoundaryBefore + "(?<prefix>" + PseudonymTokenShape.PrefixAlternation + ")-(?<digits>"
        + PseudonymTokenShape.DigitsPattern + @")(?:-(?<part>\d))?(?<ending>s)?" + PseudonymTokenShape.BoundaryAfter;

    public static string RestoreText(string? text, PseudonymMap map, out int unknownCount) =>
        RestoreText(text, 0, map, out unknownCount);

    internal static string RestoreText(string? text, int startAt, PseudonymMap map, out int unknownCount)
    {
        var unknown = 0;
        if (string.IsNullOrEmpty(text))
        {
            unknownCount = 0;
            return text ?? string.Empty;
        }

        var restored = Token().Replace(text, match => Replace(match, map, ref unknown), -1, startAt);
        unknownCount = unknown;
        return restored;
    }

    private static string Replace(Match match, PseudonymMap map, ref int unknown)
    {
        var prefix = match.Groups["prefix"].Value;
        var hasEnding = match.Groups["ending"].Success;
        var isName = string.Equals(prefix, PseudonymDefaults.NamePrefix, StringComparison.Ordinal);
        if (hasEnding && !isName)
        {
            return match.Value;
        }

        var canonical = prefix + PseudonymDefaults.TokenSeparator + match.Groups["digits"].Value
            + (match.Groups["part"].Success ? PseudonymDefaults.TokenSeparator + match.Groups["part"].Value : string.Empty);
        if (map.TryRestore(canonical, out var surface))
        {
            return hasEnding ? surface + PseudonymDefaults.PossessiveEnding : surface;
        }

        unknown++;
        return match.Value;
    }

    [GeneratedRegex(TokenPattern, RegexOptions.CultureInvariant)]
    private static partial Regex Token();
}
