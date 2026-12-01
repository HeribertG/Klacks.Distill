// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that judges and builds Mastodon ids. An id is 1 to <see cref="MaxLength"/> ASCII digits without a leading zero (so
/// never zero, never signed, never spaced); anything else, including the non-numeric forms an unofficial server may use, is refused
/// and never stored. The external id of a message is <c>notificationId:statusId</c>: the status id travels in it because the open link
/// needs it. Two ids compare by <see cref="NotificationCursorRule.CompareIds"/>.
/// </summary>
public static class MastodonId
{
    public const int MaxLength = 24;

    private const char Separator = ':';
    private const char LeadingZero = '0';
    private const int PartCount = 2;
    private const string NotAnIdMessage = "A Mastodon id is 1 to 24 digits without a leading zero.";

    public static bool IsId([NotNullWhen(true)] string? value) =>
        !string.IsNullOrEmpty(value)
        && value.Length <= MaxLength
        && value[0] != LeadingZero
        && value.All(char.IsAsciiDigit);

    public static string BuildExternalId(string notificationId, string statusId)
    {
        if (!IsId(notificationId))
        {
            throw new ArgumentException(NotAnIdMessage, nameof(notificationId));
        }

        if (!IsId(statusId))
        {
            throw new ArgumentException(NotAnIdMessage, nameof(statusId));
        }

        return $"{notificationId}{Separator}{statusId}";
    }

    public static bool TryParseExternalId(
        string? externalId, [NotNullWhen(true)] out string? notificationId, [NotNullWhen(true)] out string? statusId)
    {
        notificationId = null;
        statusId = null;
        var parts = (externalId ?? string.Empty).Split(Separator);
        if (parts.Length != PartCount || !IsId(parts[0]) || !IsId(parts[1]))
        {
            return false;
        }

        notificationId = parts[0];
        statusId = parts[1];
        return true;
    }
}
