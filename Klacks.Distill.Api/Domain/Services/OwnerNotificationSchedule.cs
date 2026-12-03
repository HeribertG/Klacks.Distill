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

    /// <summary>
    /// The earliest time a message may go when only the schedule counts (the cap, the retry time and the quiet hours, not whether
    /// anything is due or the channel is ready); null when a message may go now. The wall-clock offset of now is assumed to hold
    /// until then.
    /// </summary>
    /// <param name="nowUtc">The current time in UTC</param>
    /// <param name="localNow">The current time on the installation's wall clock</param>
    /// <param name="lastSentUtc">When the last message was reserved, null when none was sent yet</param>
    /// <param name="nextAttemptUtc">Earliest time of the next attempt after a failed one, null when there is none</param>
    /// <param name="quietStartHour">First hour of the quiet window</param>
    /// <param name="quietEndHour">First hour after the quiet window</param>
    /// <param name="minHoursBetweenMessages">Cap: hours between two messages</param>
    public static DateTime? NextAllowedUtc(
        DateTime nowUtc,
        DateTime localNow,
        DateTime? lastSentUtc,
        DateTime? nextAttemptUtc,
        int quietStartHour,
        int quietEndHour,
        int minHoursBetweenMessages)
    {
        var offset = localNow - nowUtc;
        var earliest = nowUtc;
        if (lastSentUtc is { } last && last.AddHours(minHoursBetweenMessages) > earliest)
        {
            earliest = last.AddHours(minHoursBetweenMessages);
        }

        if (nextAttemptUtc is { } next && next > earliest)
        {
            earliest = next;
        }

        var local = earliest + offset;
        if (IsQuiet(TimeOnly.FromDateTime(local), quietStartHour, quietEndHour))
        {
            var quietEnd = local.Date.AddHours(quietEndHour);
            if (local.Hour >= quietStartHour)
            {
                quietEnd = quietEnd.AddDays(1);
            }

            earliest = DateTime.SpecifyKind(quietEnd - offset, DateTimeKind.Utc);
        }

        return earliest > nowUtc ? earliest : null;
    }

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
