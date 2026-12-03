// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Settles the instant from which a note counts as new: the mark the owner's last look at the dashboard left, or 24 hours back when
/// there is none, when it lies in the future or when it is older than seven days. Always a UTC time.
/// @param requested - The mark sent by the UI; may be null
/// @param nowUtc - The current instant
/// </summary>

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

internal static class StartGreetingSince
{
    internal static DateTime Resolve(DateTimeOffset? requested, DateTime nowUtc)
    {
        var fallback = nowUtc.AddHours(-StartGreetingDefaults.SinceFallbackHours);
        if (requested is not { } mark)
        {
            return fallback;
        }

        var markUtc = mark.UtcDateTime;
        return markUtc > nowUtc || markUtc < nowUtc.AddDays(-StartGreetingDefaults.SinceMaxAgeDays) ? fallback : markUtc;
    }
}
