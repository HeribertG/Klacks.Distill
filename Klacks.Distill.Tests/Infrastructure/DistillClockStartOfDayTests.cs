// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.Time;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The start of a local day in UTC for a zone whose clock changes at midnight (Cuba): on the day the midnight is skipped the day starts
/// at the first local time that exists, on the day the midnight occurs twice it starts at the earlier instant. Either way the start
/// belongs to that local day and one tick earlier belongs to the day before. The days are found from the zone's own rules, so the test
/// does not depend on the year's dates.
/// </summary>
[TestFixture]
public class DistillClockStartOfDayTests
{
    private const string ZoneWithMidnightChanges = "America/Havana";
    private const int FirstYear = 2024;
    private const int YearsSearched = 4;

    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(ZoneWithMidnightChanges);

    [Test]
    public void A_skipped_midnight_starts_the_day_at_the_first_local_time_that_exists()
    {
        var day = FindDay(midnight => Zone.IsInvalidTime(midnight));

        var start = Clock().GetStartOfDayUtc(day);

        AssertStartsDay(start, day);
        Zone.IsInvalidTime(DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(start, Zone), DateTimeKind.Unspecified)).ShouldBeFalse();
    }

    [Test]
    public void A_midnight_that_occurs_twice_starts_the_day_at_the_earlier_instant()
    {
        var day = FindDay(midnight => Zone.IsAmbiguousTime(midnight));
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        var earlier = midnight - Zone.GetAmbiguousTimeOffsets(midnight).Max();

        var start = Clock().GetStartOfDayUtc(day);

        start.ShouldBe(DateTime.SpecifyKind(earlier, DateTimeKind.Utc));
        start.Kind.ShouldBe(DateTimeKind.Utc);
    }

    private static void AssertStartsDay(DateTime startUtc, DateOnly day)
    {
        startUtc.Kind.ShouldBe(DateTimeKind.Utc);
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(startUtc, Zone)).ShouldBe(day);
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(startUtc.AddTicks(-1), Zone)).ShouldBe(day.AddDays(-1));
    }

    private static DateOnly FindDay(Func<DateTime, bool> condition)
    {
        var first = new DateOnly(FirstYear, 1, 1);
        var last = first.AddYears(YearsSearched);
        for (var day = first; day < last; day = day.AddDays(1))
        {
            if (condition(day.ToDateTime(TimeOnly.MinValue)))
            {
                return day;
            }
        }

        Assert.Fail($"The zone {ZoneWithMidnightChanges} has no such midnight from {FirstYear} on; the test proves nothing here.");
        return default;
    }

    private static DistillClock Clock() => new(
        new ManualTimeProvider(new DateTimeOffset(FirstYear, 1, 1, 0, 0, 0, TimeSpan.Zero)),
        Options.Create(new DistillOptions { TimeZoneId = ZoneWithMidnightChanges }));
}
