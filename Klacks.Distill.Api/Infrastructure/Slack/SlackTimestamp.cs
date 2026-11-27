// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Slack timestamps ("1764230400.123456") are kept as Slack's exact strings and compared as decimal numbers, never as text. A value
/// that does not parse sorts before every valid one.
/// </summary>
internal static class SlackTimestamp
{
    private const NumberStyles Style = NumberStyles.AllowDecimalPoint;
    private const string WireFormat = "0.000000";
    private const decimal MillisecondsPerSecond = 1000m;

    internal static readonly IComparer<string?> Comparer = Comparer<string?>.Create(Compare);

    internal static int Compare(string? left, string? right)
    {
        var leftValid = TryParse(left, out var leftSeconds);
        var rightValid = TryParse(right, out var rightSeconds);
        return (leftValid, rightValid) switch
        {
            (true, true) => leftSeconds.CompareTo(rightSeconds),
            (true, false) => 1,
            (false, true) => -1,
            _ => 0,
        };
    }

    internal static bool IsNewer(string candidate, string? reference) => reference is null || Compare(candidate, reference) > 0;

    internal static string Newer(string? left, string right) => left is null || Compare(right, left) > 0 ? right : left;

    internal static DateTime ToUtc(string ts) =>
        TryParse(ts, out var seconds)
            ? DateTimeOffset.FromUnixTimeMilliseconds((long)decimal.Truncate(seconds * MillisecondsPerSecond)).UtcDateTime
            : DateTime.UnixEpoch;

    internal static string FromUtc(DateTime utc) =>
        ((decimal)(utc - DateTime.UnixEpoch).Ticks / TimeSpan.TicksPerSecond).ToString(WireFormat, CultureInfo.InvariantCulture);

    private static bool TryParse(string? ts, out decimal seconds) => decimal.TryParse(ts, Style, CultureInfo.InvariantCulture, out seconds);
}
