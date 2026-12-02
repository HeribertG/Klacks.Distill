// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that judges Discourse ids (a post id, a notification id, a forum user id): 1 to <see cref="MaxLength"/> ASCII digits
/// without a leading zero, so never zero, never signed, never spaced. Anything else is refused and never stored. The external id of a
/// Discourse message is the post id alone: notifications are destroyed and recreated by the forum, the post id stays.
/// </summary>
public static class DiscourseId
{
    public const int MaxLength = 18;

    private const char LeadingZero = '0';

    public static bool IsId([NotNullWhen(true)] string? value) =>
        !string.IsNullOrEmpty(value)
        && value.Length <= MaxLength
        && value[0] != LeadingZero
        && value.All(char.IsAsciiDigit);
}
