// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Greeting;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The mark from which a note counts as new: the sent one, or 24 hours back when it is missing, in the future or older than a week.
/// </summary>
[TestFixture]
public class StartGreetingSinceTests
{
    private static readonly DateTime Now = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_missing_mark_is_24_hours_back()
    {
        StartGreetingSince.Resolve(null, Now).ShouldBe(Now.AddHours(-StartGreetingDefaults.SinceFallbackHours));
    }

    [Test]
    public void A_mark_inside_the_window_is_used_as_sent_in_utc()
    {
        var mark = new DateTimeOffset(2026, 12, 2, 18, 30, 0, TimeSpan.FromHours(1));

        var resolved = StartGreetingSince.Resolve(mark, Now);

        resolved.ShouldBe(new DateTime(2026, 12, 2, 17, 30, 0, DateTimeKind.Utc));
        resolved.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Test]
    public void A_mark_in_the_future_is_replaced_by_24_hours_back()
    {
        StartGreetingSince.Resolve(new DateTimeOffset(Now.AddMinutes(1)), Now).ShouldBe(Now.AddHours(-StartGreetingDefaults.SinceFallbackHours));
    }

    [Test]
    public void A_mark_older_than_seven_days_is_replaced_by_24_hours_back_and_one_of_exactly_seven_days_is_kept()
    {
        var edge = new DateTimeOffset(Now.AddDays(-StartGreetingDefaults.SinceMaxAgeDays));

        StartGreetingSince.Resolve(edge, Now).ShouldBe(edge.UtcDateTime);
        StartGreetingSince.Resolve(edge.AddTicks(-1), Now).ShouldBe(Now.AddHours(-StartGreetingDefaults.SinceFallbackHours));
    }
}
