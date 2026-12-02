// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.Time;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The wall-clock time of the installation: it follows the configured zone, crosses a daylight-saving change correctly, and is the
/// UTC wall clock when the zone is UTC.
/// </summary>
[TestFixture]
public class DistillClockLocalTimeTests
{
    private const string ZurichZone = "Europe/Zurich";

    private static DistillClock ClockAt(DateTime utc, string zoneId) =>
        new(new ManualTimeProvider(new DateTimeOffset(utc, TimeSpan.Zero)), Options.Create(new DistillOptions { TimeZoneId = zoneId }));

    [Test]
    public void Local_now_follows_the_configured_zone()
    {
        var clock = ClockAt(new DateTime(2026, 12, 2, 21, 30, 0, DateTimeKind.Utc), ZurichZone);

        clock.LocalNow.ShouldBe(new DateTime(2026, 12, 2, 22, 30, 0));
    }

    [TestCase(2027, 3, 28, 0, 59, 1, 59)]
    [TestCase(2027, 3, 28, 1, 0, 3, 0)]
    [TestCase(2026, 10, 25, 0, 59, 2, 59)]
    [TestCase(2026, 10, 25, 1, 0, 2, 0)]
    public void Local_now_crosses_the_daylight_saving_change(
        int year, int month, int day, int utcHour, int utcMinute, int localHour, int localMinute)
    {
        var clock = ClockAt(new DateTime(year, month, day, utcHour, utcMinute, 0, DateTimeKind.Utc), ZurichZone);

        clock.LocalNow.ShouldBe(new DateTime(year, month, day, localHour, localMinute, 0));
    }

    [Test]
    public void Utc_zone_gives_utc_wall_clock()
    {
        var clock = ClockAt(new DateTime(2026, 12, 2, 21, 30, 0, DateTimeKind.Utc), TimeZoneInfo.Utc.Id);

        clock.LocalNow.ShouldBe(new DateTime(2026, 12, 2, 21, 30, 0));
    }

    [Test]
    public void Local_now_and_today_agree_on_the_date()
    {
        var clock = ClockAt(new DateTime(2026, 12, 2, 23, 30, 0, DateTimeKind.Utc), ZurichZone);

        DateOnly.FromDateTime(clock.LocalNow).ShouldBe(clock.Today);
        clock.Today.ShouldBe(new DateOnly(2026, 12, 3));
    }
}
