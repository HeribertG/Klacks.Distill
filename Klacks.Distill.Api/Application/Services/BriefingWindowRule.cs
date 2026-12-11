// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Decides from which instant a note counts as new for the briefing and whether the briefing is due. The start is the owner's last look
/// (the stored mark); without a mark, or with one in the future, it is 24 hours back, and a mark older than seven days counts as seven
/// days back. The briefing is due when there is no mark or the mark is at least the pause old; whether it is offered also needs a new
/// note. Every value is a UTC time from the server clock.
/// </summary>
internal static class BriefingWindowRule
{
    /// <param name="seenUtc">The stored mark; null before the first look</param>
    /// <param name="nowUtc">The current instant</param>
    internal static DateTime SinceUtc(DateTime? seenUtc, DateTime nowUtc)
    {
        if (seenUtc is not { } seen || seen > nowUtc)
        {
            return nowUtc.AddHours(-BriefingDefaults.SinceFallbackHours);
        }

        var floor = nowUtc.AddDays(-BriefingDefaults.SinceMaxAgeDays);
        return seen < floor ? floor : seen;
    }

    /// <param name="seenUtc">The stored mark; null before the first look</param>
    /// <param name="nowUtc">The current instant</param>
    /// <param name="pauseHours">The effective pause in hours</param>
    internal static bool IsDue(DateTime? seenUtc, DateTime nowUtc, int pauseHours) =>
        seenUtc is not { } seen || nowUtc - seen >= TimeSpan.FromHours(pauseHours);

    /// <summary>
    /// The mark a "seen" stores: the end of the shown window the UI sends back, never later than now; without one, now. The repository
    /// never moves the stored mark backwards, so a late or repeated "seen" cannot hide notes again.
    /// </summary>
    /// <param name="untilUtc">The end of the window the briefing was read for; may be null</param>
    /// <param name="nowUtc">The current instant</param>
    internal static DateTime SeenUtc(DateTimeOffset? untilUtc, DateTime nowUtc) =>
        untilUtc is { } until && until.UtcDateTime < nowUtc ? until.UtcDateTime : nowUtc;
}
