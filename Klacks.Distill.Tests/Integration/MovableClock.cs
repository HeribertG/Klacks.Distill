// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A clock a test sets between passes, so a later pass runs at a later time. With a read step, every read of the time moves the clock
/// on by that step, like a real clock that has ticked a little between two reads.
/// The local time is the UTC time (the UTC zone) and moves with it.
/// </summary>
/// <param name="utcNow">The time the clock starts at</param>
internal sealed class MovableClock(DateTime utcNow) : IDistillClock
{
    private DateTime _utcNow = utcNow;

    public TimeSpan ReadStep { get; set; }

    public DateTime UtcNow
    {
        get
        {
            var now = _utcNow;
            _utcNow += ReadStep;
            return now;
        }
        set => _utcNow = value;
    }

    public DateOnly Today => DateOnly.FromDateTime(_utcNow);

    public DateTime GetStartOfDayUtc(DateOnly day) => DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

    public DateTime LocalNow => _utcNow;

    public DateTime GetLocalTime(DateTime utc) => utc;
}
