// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The test clock itself: a timer with a period keeps its cadence when the clock jumps past a due time (it fires once per advance
/// and is armed again for the next multiple of its period, strictly after the new time), a timer without a period fires once, and
/// the timestamp moves only with the clock.
/// </summary>
[TestFixture]
public class ManualTimeProviderTests
{
    private const int PeriodSeconds = 60;

    private static readonly DateTimeOffset Start = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void A_periodic_timer_keeps_its_cadence_after_a_jump_past_the_due_time()
    {
        var time = new ManualTimeProvider(Start);
        var fired = 0;
        using var timer = time.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(PeriodSeconds), TimeSpan.FromSeconds(PeriodSeconds));

        time.Advance(TimeSpan.FromSeconds(PeriodSeconds + 10));
        fired.ShouldBe(1);
        time.Advance(TimeSpan.FromSeconds(PeriodSeconds - 11));
        fired.ShouldBe(1);
        time.Advance(TimeSpan.FromSeconds(1));
        fired.ShouldBe(2);
    }

    [Test]
    public void A_timer_hit_exactly_on_its_due_time_is_armed_for_the_next_period_and_not_for_the_same_instant()
    {
        var time = new ManualTimeProvider(Start);
        var fired = 0;
        using var timer = time.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(PeriodSeconds), TimeSpan.FromSeconds(PeriodSeconds));

        time.Advance(TimeSpan.FromSeconds(PeriodSeconds));
        time.Advance(TimeSpan.Zero);
        fired.ShouldBe(1);
        time.Advance(TimeSpan.FromSeconds(PeriodSeconds));
        fired.ShouldBe(2);
    }

    [Test]
    public void A_long_jump_fires_once_and_lands_on_the_next_multiple_of_the_period()
    {
        var time = new ManualTimeProvider(Start);
        var fired = 0;
        using var timer = time.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(PeriodSeconds), TimeSpan.FromSeconds(PeriodSeconds));

        time.Advance(TimeSpan.FromSeconds(PeriodSeconds * 3 + 5));
        fired.ShouldBe(1);
        time.Advance(TimeSpan.FromSeconds(PeriodSeconds - 6));
        fired.ShouldBe(1);
        time.Advance(TimeSpan.FromSeconds(1));
        fired.ShouldBe(2);
    }

    [Test]
    public void A_timer_without_a_period_fires_once()
    {
        var time = new ManualTimeProvider(Start);
        var fired = 0;
        using var timer = time.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(PeriodSeconds), Timeout.InfiniteTimeSpan);

        time.Advance(TimeSpan.FromSeconds(PeriodSeconds * 3));

        fired.ShouldBe(1);
    }

    [Test]
    public void The_timestamp_moves_with_the_clock_only()
    {
        var time = new ManualTimeProvider(Start);
        var first = time.GetTimestamp();

        time.GetElapsedTime(first).ShouldBe(TimeSpan.Zero);
        time.Advance(TimeSpan.FromSeconds(PeriodSeconds));

        time.GetElapsedTime(first).ShouldBe(TimeSpan.FromSeconds(PeriodSeconds));
    }
}
