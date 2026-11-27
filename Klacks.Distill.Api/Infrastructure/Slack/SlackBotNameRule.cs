// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Decides whether a name a bot or app message carries itself (<c>bot_profile.name</c>, <c>username</c>) may be shown. Any app chooses
/// that name freely, so a name with Slack markup or an angle bracket (also in its escaped form <c>&amp;lt;</c>/<c>&amp;gt;</c>, which
/// covers <c>&lt;@…&gt;</c>, <c>&lt;#…&gt;</c>, <c>&lt;!…&gt;</c> and closing tags of a prompt block), or with a word shaped like a
/// Slack id (an upper-case <c>U</c>, <c>W</c>, <c>B</c>, <c>C</c>, <c>D</c>, <c>G</c> or <c>T</c>, then at least six upper-case letters
/// or digits with at least one digit), counts as no name and is never rendered. The id part is kept broad on purpose, although it
/// also blanks app names such as <c>BUILD2024</c>: Slack documents its ids as opaque, without a fixed length (Slack's changelog of March 2020:
/// up to 11 characters, possibly longer), so no narrower shape is safe. A person's name is not checked by this rule.
/// </summary>
internal static partial class SlackBotNameRule
{
    private const string OpeningBracket = "<";
    private const string ClosingBracket = ">";
    private const string EscapedOpeningBracket = "&lt;";
    private const string EscapedClosingBracket = "&gt;";

    internal static string Usable(string cleanedName) =>
        cleanedName.Contains(OpeningBracket, StringComparison.Ordinal)
        || cleanedName.Contains(ClosingBracket, StringComparison.Ordinal)
        || cleanedName.Contains(EscapedOpeningBracket, StringComparison.OrdinalIgnoreCase)
        || cleanedName.Contains(EscapedClosingBracket, StringComparison.OrdinalIgnoreCase)
        || IdToken().IsMatch(cleanedName)
            ? string.Empty
            : cleanedName;

    [GeneratedRegex("(?<![A-Za-z0-9])[UWBCDGT](?=[A-Z0-9]*[0-9])[A-Z0-9]{6,}(?![A-Za-z0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex IdToken();
}
