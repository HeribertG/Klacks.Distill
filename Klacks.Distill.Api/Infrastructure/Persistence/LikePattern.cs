// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// Builds the pattern of a "contains" match for ILIKE: the wildcards and the escape character in the user's word are
/// escaped, so they match themselves, and the word is wrapped in <c>%</c>. Use it with <see cref="EscapeCharacter"/>.
/// </summary>
public static class LikePattern
{
    public const string EscapeCharacter = "\\";

    private const string AnyText = "%";
    private const string AnyCharacter = "_";

    public static string Contains(string term)
    {
        var escaped = term
            .Replace(EscapeCharacter, EscapeCharacter + EscapeCharacter, StringComparison.Ordinal)
            .Replace(AnyText, EscapeCharacter + AnyText, StringComparison.Ordinal)
            .Replace(AnyCharacter, EscapeCharacter + AnyCharacter, StringComparison.Ordinal);
        return AnyText + escaped + AnyText;
    }
}
