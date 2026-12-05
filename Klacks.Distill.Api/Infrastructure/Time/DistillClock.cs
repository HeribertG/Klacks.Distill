// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Time;

/// <summary>
/// The one clock of the installation: UTC now, "today" and the wall-clock time in the configured time zone, and the UTC instant at which a day of that zone
/// begins. A midnight the zone skips (a clock change at 00:00) starts the day at the first local time that exists; a midnight that
/// occurs twice starts it at the earlier of the two instants.
/// </summary>
/// <param name="timeProvider">System clock, replaceable in tests</param>
/// <param name="options">Configured time zone id</param>
public sealed class DistillClock(TimeProvider timeProvider, IOptions<DistillOptions> options) : IDistillClock
{
    private const int MinutesSearchedForAnExistingTime = 24 * 60;

    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);

    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(LocalNow);

    public DateTime LocalNow => TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _zone).DateTime;

    public DateTime GetLocalTime(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zone);

    public DateTime GetStartOfDayUtc(DateOnly day)
    {
        var local = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        for (var minute = 0; minute < MinutesSearchedForAnExistingTime && _zone.IsInvalidTime(local); minute++)
        {
            local = local.AddMinutes(1);
        }

        if (_zone.IsAmbiguousTime(local))
        {
            var latestOffset = _zone.GetAmbiguousTimeOffsets(local).Max();
            return DateTime.SpecifyKind(local - latestOffset, DateTimeKind.Utc);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, _zone);
    }
}
