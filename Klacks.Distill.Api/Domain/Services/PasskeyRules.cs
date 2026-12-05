// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The rules of the passkeys that need no library: the signature counter of an assertion must grow, except for an authenticator that
/// never counts (stored and presented both 0, as synced passkeys do); a counter that stands still or goes back hints at a cloned
/// authenticator and is refused. A label is trimmed, must not be empty, at most <see cref="PasskeyDefaults.LabelMaxLength"/> characters
/// and free of control characters.
/// </summary>
public static class PasskeyRules
{
    /// <param name="stored">The counter of the last accepted use</param>
    /// <param name="presented">The counter the authenticator signed now</param>
    public static bool IsSignCountAcceptable(long stored, long presented) =>
        (stored == 0 && presented == 0) || presented > stored;

    /// <param name="label">The label the owner typed</param>
    /// <returns>The label to store, or null when it is empty, too long or holds a control character</returns>
    public static string? NormalizeLabel(string? label)
    {
        var trimmed = label?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > PasskeyDefaults.LabelMaxLength || trimmed.Any(char.IsControl)
            ? null
            : trimmed;
    }
}
