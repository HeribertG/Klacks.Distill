// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one rule that cleans the display name of an account, where the name is chosen by the user or taken from Slack: surrounding
/// spaces are trimmed, control characters are removed, every line break becomes one space, the result is cut to
/// <see cref="FieldLimits.NameLength"/> and trimmed again. An empty result means the name is unusable.
/// </summary>
public static class AccountDisplayNameRule
{
    /// <summary>
    /// Returns the cleaned name; null becomes an empty string.
    /// </summary>
    /// <param name="name">The name as typed or received</param>
    public static string Normalize(string? name) =>
        TextSanitizer.Clean(name?.Trim(), FieldLimits.NameLength, allowLineBreaks: false).Trim();
}
