// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The cooldown of the owner's test message: it is measured on the monotonic timestamp of the time provider (a wall clock that
/// jumps back or forward changes nothing), a look at the remaining time never uses up the slot, and the slot frees exactly when
/// the cooldown is over.
/// </summary>
[TestFixture]
public class OwnerNotificationTestGateTests
{
    private const int CooldownSeconds = 60;
    private const int OneHourSeconds = 3600;

    private static readonly DateTimeOffset Start = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void The_slot_frees_exactly_when_the_cooldown_is_over()
    {
        var time = new ManualTimeProvider(Start);
        var gate = new OwnerNotificationTestGate(time);

        gate.TryEnter().ShouldBeTrue();
        gate.TryEnter().ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(CooldownSeconds - 1));
        gate.TryEnter().ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(1));
        gate.TryEnter().ShouldBeTrue();
    }

    [Test]
    public void The_remaining_time_is_read_only_and_counts_down()
    {
        var time = new ManualTimeProvider(Start);
        var gate = new OwnerNotificationTestGate(time);

        gate.RemainingCooldown().ShouldBe(TimeSpan.Zero);
        gate.RemainingCooldown().ShouldBe(TimeSpan.Zero);
        gate.TryEnter().ShouldBeTrue();
        gate.RemainingCooldown().ShouldBe(TimeSpan.FromSeconds(CooldownSeconds));
        time.Advance(TimeSpan.FromSeconds(20));
        gate.RemainingCooldown().ShouldBe(TimeSpan.FromSeconds(CooldownSeconds - 20));
        gate.RemainingCooldown().ShouldBe(TimeSpan.FromSeconds(CooldownSeconds - 20));
        time.Advance(TimeSpan.FromSeconds(CooldownSeconds));
        gate.RemainingCooldown().ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public void A_look_at_the_remaining_time_does_not_use_up_the_slot()
    {
        var gate = new OwnerNotificationTestGate(new ManualTimeProvider(Start));

        gate.RemainingCooldown();

        gate.TryEnter().ShouldBeTrue();
    }

    [Test]
    public void A_wall_clock_that_jumps_back_does_not_extend_the_cooldown()
    {
        var time = new SteppedTimeProvider();
        var gate = new OwnerNotificationTestGate(time);
        gate.TryEnter().ShouldBeTrue();

        time.Seconds += CooldownSeconds + 1;
        time.Utc = Start.AddSeconds(-OneHourSeconds);

        gate.TryEnter().ShouldBeTrue();
    }

    [Test]
    public void A_wall_clock_that_jumps_forward_does_not_end_the_cooldown_early()
    {
        var time = new SteppedTimeProvider();
        var gate = new OwnerNotificationTestGate(time);
        gate.TryEnter().ShouldBeTrue();

        time.Seconds += 1;
        time.Utc = Start.AddSeconds(OneHourSeconds);

        gate.TryEnter().ShouldBeFalse();
    }

    private sealed class SteppedTimeProvider : TimeProvider
    {
        public long Seconds { get; set; }

        public DateTimeOffset Utc { get; set; } = Start;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Seconds * TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow() => Utc;
    }
}
