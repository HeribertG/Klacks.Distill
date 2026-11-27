// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one rule that cleans the display name of an account, on every create (password mailbox, Microsoft, Slack) and on rename,
/// where the name is chosen by the user or taken from Slack. It is the cleaning of chat names (<see cref="TextSanitizer.CleanName"/>):
/// surrounding spaces are trimmed, control characters and format characters (bidirectional controls, zero-width space, byte order
/// mark, tag characters) are removed while the zero-width non-joiner and joiner stay, every line break becomes one space, the result
/// is cut to <see cref="FieldLimits.NameLength"/> and trimmed again. An empty result means the name is unusable.
/// </summary>
public static class AccountDisplayNameRule
{
    /// <summary>
    /// Returns the cleaned name; null becomes an empty string.
    /// </summary>
    /// <param name="name">The name as typed or received</param>
    public static string Normalize(string? name) => TextSanitizer.CleanName(name?.Trim(), FieldLimits.NameLength);
}
