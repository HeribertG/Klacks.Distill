// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that judges Misskey ids (a note id, a chat message id, a user id, a notification id): <see cref="MinLength"/> to
/// <see cref="MaxLength"/> ASCII letters and digits, so never signed, spaced or ending in a line break. The shortest server format is
/// 10 characters, the longest 26. A server uses one format of fixed length whose leading characters are the creation time, so two
/// ids of one server order by <see cref="NotificationCursorRule.CompareIds"/> like their creation times. Anything else is refused and
/// never stored, sent or put into a link.
/// </summary>
public static partial class MisskeyId
{
    public const int MinLength = 10;
    public const int MaxLength = 26;

    [GeneratedRegex(@"\A[0-9A-Za-z]{10,26}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    public static bool IsId([NotNullWhen(true)] string? value) => value is not null && Shape().IsMatch(value);
}
