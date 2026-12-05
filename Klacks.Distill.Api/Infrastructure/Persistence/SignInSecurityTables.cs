// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The tables <c>auth_throttle</c> and <c>sign_in_event</c> and the rules the database keeps on them: counts and lock levels are not
/// negative; the kind, outcome, method and device names of a log row are known values. Also the lock a brake reservation takes on
/// <c>auth_throttle</c> for the rest of its transaction: the mode conflicts with itself and with every row change, so reservations and
/// removals run one after the other.
/// </summary>
public static class SignInSecurityTables
{
    public const string ThrottleTable = "auth_throttle";
    public const string EventTable = "sign_in_event";
    public const string EventOccurredIndexName = "ix_sign_in_event_occurred_utc";

    public const string ThrottleCountsName = "ck_auth_throttle_counts";
    public const string EventKindName = "ck_sign_in_event_kind";
    public const string EventOutcomeName = "ck_sign_in_event_outcome";
    public const string EventMethodName = "ck_sign_in_event_method";
    public const string EventDevicePlatformName = "ck_sign_in_event_device_platform";
    public const string EventDeviceBrowserName = "ck_sign_in_event_device_browser";

    public const string ThrottleLockSql = $"LOCK TABLE {ThrottleTable} IN SHARE ROW EXCLUSIVE MODE";

    public static string ThrottleCounts { get; } = "failures >= 0 AND lock_level >= 0";

    public static string EventKind { get; } = InRange<SignInEventKind>("kind");

    public static string EventOutcome { get; } = InRange<SignInEventOutcome>("outcome");

    public static string EventMethod { get; } = $"method IS NULL OR {InRange<OwnerAuthMethod>("method")}";

    public static string EventDevicePlatform { get; } = InRange<DevicePlatform>("device_platform");

    public static string EventDeviceBrowser { get; } = InRange<DeviceBrowser>("device_browser");

    private static string InRange<TEnum>(string column) where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetValues<TEnum>().Select(value => Convert.ToInt16(value)))})";
}
