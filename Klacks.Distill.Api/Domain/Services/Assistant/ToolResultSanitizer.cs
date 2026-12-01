// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Neutralizes the tool-result delimiters inside content that is about to be placed between those delimiters, so a note text, a
/// sender name or a subject cannot close its own frame and continue with forged results or forged instructions. Applied to every
/// result, not only the untrusted ones. Besides the four exact delimiters in any letter case it also catches the variants that slip
/// past an exact match: white space or format characters (zero-width non-joiner and joiner included) inside the brackets and between
/// the letters, full-width brackets, slash and colon, and no space after the colon. The pattern uses bounded gaps only and runs on the
/// non-backtracking engine, so its time is linear in the length of the text. Ported from Klacks.Api, widened.
/// @param text - Raw tool-result or skill-name text that is about to be embedded in a block
/// </summary>

using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

public static class ToolResultSanitizer
{
    private const string Gap = @"[\s\p{Cf}]{0,8}";
    private const string InsideWord = @"\p{Cf}{0,4}";
    private const string Open = @"[\[［]";
    private const string Close = @"[\]］]";
    private const string Slash = @"[/／]";
    private const string Colon = @"[:：][ ]?";
    private const string FunctionWord = "Function";
    private const string ResultsWord = "Results";
    private const string ResultWord = "Result";

    private static readonly Regex Delimiters = new(
        string.Join(
            '|',
            Open + Gap + Slash + Gap + Spelled(FunctionWord) + Gap + Spelled(ResultsWord) + Gap + Close,
            Open + Gap + Spelled(FunctionWord) + Gap + Spelled(ResultsWord) + Gap + Close,
            Open + Gap + Slash + Gap + Spelled(ResultWord) + Gap + Close,
            Open + Gap + Spelled(ResultWord) + Gap + Colon),
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static string EscapeDelimiters(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        return Delimiters.Replace(text, ToolResultMarkers.EscapedMarkerReplacement);
    }

    private static string Spelled(string word)
    {
        var pattern = new StringBuilder();
        foreach (var letter in word)
        {
            pattern.Append(letter).Append(InsideWord);
        }

        return pattern.ToString();
    }
}
