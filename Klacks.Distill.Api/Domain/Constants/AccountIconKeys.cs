// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The keys an account's icon may have, in the order the UI offers them. The comparison is ordinal and case-sensitive. No key
/// (null) means "default by kind", which the UI draws and the API never stores. The list grows over time; a stored key that is no
/// longer in it is read as no key.
/// </summary>
public static class AccountIconKeys
{
    public static readonly IReadOnlyList<string> All =
    [
        "mail-at",
        "mail-unread",
        "mail-envelope",
        "mail-alert",
        "chat-lines",
        "chat-dots",
        "chat-smile",
        "network-professional",
        "network-forum",
        "network-community",
        "network-video",
        "network-feed",
    ];

    private static readonly FrozenSet<string> Allowed = All.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// Whether the text is one of <see cref="All"/>; null is no key and so not allowed.
    /// </summary>
    /// <param name="key">The key as received or stored</param>
    public static bool IsAllowed(string? key) => key is not null && Allowed.Contains(key);

    /// <summary>
    /// Returns the key when it is allowed, otherwise null.
    /// </summary>
    /// <param name="key">The key as stored</param>
    public static string? OrNull(string? key) => IsAllowed(key) ? key : null;
}
