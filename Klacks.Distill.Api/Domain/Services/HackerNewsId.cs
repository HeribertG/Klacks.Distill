// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that judges and builds Hacker News item ids. An id is 1 to <see cref="MaxLength"/> ASCII digits without a leading
/// zero; anything else is refused and never stored or requested. The external id of a message is <c>replyId:parentId</c>: the parent
/// travels in it so that a re-read can check that the reply still hangs under the same item without a second request.
/// </summary>
public static partial class HackerNewsId
{
    public const int MaxLength = 18;

    private const char Separator = ':';
    private const int PartCount = 2;
    private const string NotAnIdMessage = "A Hacker News item id is 1 to 18 digits without a leading zero.";

    [GeneratedRegex(@"\A[1-9][0-9]{0,17}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    public static bool IsItemId([NotNullWhen(true)] string? value) => value is not null && Shape().IsMatch(value);

    public static string BuildExternalId(string replyId, string parentId)
    {
        if (!IsItemId(replyId))
        {
            throw new ArgumentException(NotAnIdMessage, nameof(replyId));
        }

        if (!IsItemId(parentId))
        {
            throw new ArgumentException(NotAnIdMessage, nameof(parentId));
        }

        return $"{replyId}{Separator}{parentId}";
    }

    public static bool TryParseExternalId(
        string? externalId, [NotNullWhen(true)] out string? replyId, [NotNullWhen(true)] out string? parentId)
    {
        replyId = null;
        parentId = null;
        var parts = (externalId ?? string.Empty).Split(Separator);
        if (parts.Length != PartCount || !IsItemId(parts[0]) || !IsItemId(parts[1]))
        {
            return false;
        }

        replyId = parts[0];
        parentId = parts[1];
        return true;
    }
}
