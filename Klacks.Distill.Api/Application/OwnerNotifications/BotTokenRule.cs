// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// What a bot token must look like before it is saved or used: digits, a colon and a run of letters, digits, underscores and
/// hyphens. A token is part of a web address, so anything that could change the address (a slash, a question mark, a hash, a dot,
/// white space) is refused; the check is repeated before every call.
/// </summary>
public static partial class BotTokenRule
{
    public const string Pattern = @"\A[0-9]{5,16}:[A-Za-z0-9_-]{30,64}\z";

    /// <param name="botToken">The token as it would be used</param>
    public static bool IsValid(string? botToken) => botToken is not null && Token().IsMatch(botToken);

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant)]
    private static partial Regex Token();
}
