// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A clock that always shows one instant; its local time is that instant too (the UTC zone).
/// </summary>
/// <param name="utcNow">The instant the clock shows</param>
internal sealed class FixedClock(DateTime utcNow) : IDistillClock
{
    public DateTime UtcNow => utcNow;

    public DateOnly Today => DateOnly.FromDateTime(utcNow);

    public DateTime GetStartOfDayUtc(DateOnly day) => DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

    public DateTime LocalNow => utcNow;

    public DateTime GetLocalTime(DateTime utc) => utc;
}
