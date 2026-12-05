// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The one clock of the installation: UTC now, "today" in the installation time zone, and the UTC instant at which a day of that
/// zone begins (so a day of the owner is the half-open range from the start of the day to the start of the next one).
/// </summary>
public interface IDistillClock
{
    DateTime UtcNow { get; }

    DateOnly Today { get; }

    DateTime GetStartOfDayUtc(DateOnly day);

    DateTime LocalNow { get; }

    /// <summary>The installation's wall-clock time of a moment.</summary>
    /// <param name="utc">The moment in UTC</param>
    DateTime GetLocalTime(DateTime utc);
}
