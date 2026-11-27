// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// What a pasted Slack token must look like before anything is sent: a user token (<c>xoxp-</c>) of visible ASCII characters,
/// surrounding spaces allowed and trimmed, at most 800 characters. A line break, a tab or any other control character anywhere is
/// refused. A bot (<c>xoxb-</c>), refresh (<c>xoxe-</c>) or app-level (<c>xapp-</c>) token is refused with 400 by model validation
/// and never reaches Slack; <see cref="IsUserToken"/> repeats the check right before a token would be sent.
/// </summary>
public static partial class SlackTokenRules
{
    public const string UserTokenPrefix = "xoxp-";
    public const string UserTokenPattern = @"\A *xoxp-[\x21-\x7E]+ *\z";

    public static string Normalize(string token) => token.Trim();

    /// <param name="token">The token as it would be sent</param>
    /// <returns>True only for a token that matches <see cref="UserTokenPattern"/> and is not longer than the input limit</returns>
    public static bool IsUserToken(string? token) =>
        token is not null && token.Length <= FieldLimits.SecretInputLength && UserToken().IsMatch(token);

    [GeneratedRegex(UserTokenPattern, RegexOptions.CultureInvariant)]
    private static partial Regex UserToken();
}
