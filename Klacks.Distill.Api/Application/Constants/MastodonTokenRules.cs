// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// What a pasted Mastodon access token must look like before anything is sent: 16 to 200 visible ASCII characters, surrounding
/// spaces allowed and trimmed. A line break, a tab, an inner space or any other control or non-ASCII character is refused.
/// <see cref="IsToken"/> repeats the check right before a token would be sent.
/// </summary>
public static partial class MastodonTokenRules
{
    public const string TokenPattern = @"\A *[\x21-\x7E]{16,200} *\z";

    public static string Normalize(string token) => token.Trim();

    /// <param name="token">The token as it would be sent</param>
    /// <returns>True only for a token that matches <see cref="TokenPattern"/> and is not longer than the input limit</returns>
    public static bool IsToken(string? token) =>
        token is not null && token.Length <= FieldLimits.SecretInputLength && Token().IsMatch(token);

    [GeneratedRegex(TokenPattern, RegexOptions.CultureInvariant)]
    private static partial Regex Token();
}
