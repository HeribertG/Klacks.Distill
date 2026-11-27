// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that builds the external id of a chat message from its conversation id and its Slack timestamp, and reads both
/// back, and the alphabet rules for Slack ids (<see cref="IsSlackId"/>: conversation, user and team ids) and timestamps
/// (<see cref="IsTimestamp"/>). The conversation id is ASCII letters and digits; the timestamp is digits, one point, digits. Both are at most
/// <see cref="FieldLimits.ChatIdLength"/> characters. An edited message keeps its timestamp and therefore its id.
/// </summary>
public static class ChatMessageId
{
    private const char Separator = ':';
    private const char TimestampPoint = '.';
    private const int PartCount = 2;

    public static string Build(string conversationId, string ts) => $"{conversationId}{Separator}{ts}";

    public static bool TryParse(
        string externalId, [NotNullWhen(true)] out string? conversationId, [NotNullWhen(true)] out string? ts)
    {
        conversationId = null;
        ts = null;
        var parts = externalId.Split(Separator);
        if (parts.Length != PartCount || !IsSlackId(parts[0]) || !IsTimestamp(parts[1]))
        {
            return false;
        }

        conversationId = parts[0];
        ts = parts[1];
        return true;
    }

    public static bool IsSlackId([NotNullWhen(true)] string? value) =>
        value is { Length: > 0 and <= FieldLimits.ChatIdLength } && value.All(char.IsAsciiLetterOrDigit);

    public static bool IsTimestamp(string value)
    {
        var point = value.IndexOf(TimestampPoint);
        return value.Length <= FieldLimits.ChatIdLength
            && point > 0
            && point < value.Length - 1
            && value.Remove(point, 1).All(char.IsAsciiDigit);
    }
}
