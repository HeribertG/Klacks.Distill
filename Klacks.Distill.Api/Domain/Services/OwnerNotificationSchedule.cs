// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// When a message to the owner may go out: not in the quiet hours (local time of day from the start hour until the end hour of the
/// next morning), at most one message per minimum number of hours, and not before a retry time. The caller passes the numbers
/// (Application <c>OwnerNotificationRules</c>) and the local wall-clock time, so the rule never reads a clock or a zone.
/// </summary>
public static class OwnerNotificationSchedule
{
    /// <param name="localTime">The time of day on the installation's wall clock</param>
    /// <param name="quietStartHour">First hour of the quiet window</param>
    /// <param name="quietEndHour">First hour after the quiet window</param>
    public static bool IsQuiet(TimeOnly localTime, int quietStartHour, int quietEndHour) =>
        localTime.Hour >= quietStartHour || localTime.Hour < quietEndHour;

    /// <param name="nowUtc">The current time in UTC</param>
    /// <param name="lastSentUtc">When the last message was reserved, null when none was sent yet</param>
    /// <param name="minHoursBetweenMessages">Cap: hours between two messages</param>
    public static bool CapAllows(DateTime nowUtc, DateTime? lastSentUtc, int minHoursBetweenMessages) =>
        lastSentUtc is null || nowUtc >= lastSentUtc.Value.AddHours(minHoursBetweenMessages);

    /// <param name="localTime">The time of day on the installation's wall clock</param>
    /// <param name="nowUtc">The current time in UTC</param>
    /// <param name="lastSentUtc">When the last message was reserved, null when none was sent yet</param>
    /// <param name="nextAttemptUtc">Earliest time of the next attempt after a failed one, null when there is none</param>
    /// <param name="quietStartHour">First hour of the quiet window</param>
    /// <param name="quietEndHour">First hour after the quiet window</param>
    /// <param name="minHoursBetweenMessages">Cap: hours between two messages</param>
    public static bool MaySend(
        TimeOnly localTime,
        DateTime nowUtc,
        DateTime? lastSentUtc,
        DateTime? nextAttemptUtc,
        int quietStartHour,
        int quietEndHour,
        int minHoursBetweenMessages) =>
        !IsQuiet(localTime, quietStartHour, quietEndHour)
        && CapAllows(nowUtc, lastSentUtc, minHoursBetweenMessages)
        && (nextAttemptUtc is null || nowUtc >= nextAttemptUtc.Value);
}
