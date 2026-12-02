// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The quiet hours (22:00 until 07:00 local) and the two-hour cap between two messages, with the owner's numbers from
/// <see cref="OwnerNotificationRules"/>.
/// </summary>
[TestFixture]
public class OwnerNotificationScheduleTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);
    private static readonly TimeOnly Daytime = new(10, 0);

    private static bool MaySend(TimeOnly local, DateTime? lastSentUtc, DateTime? nextAttemptUtc) =>
        OwnerNotificationSchedule.MaySend(
            local,
            Now,
            lastSentUtc,
            nextAttemptUtc,
            OwnerNotificationRules.QuietStartHour,
            OwnerNotificationRules.QuietEndHour,
            OwnerNotificationRules.MinHoursBetweenMessages);

    [TestCase("21:59", false)]
    [TestCase("22:00", true)]
    [TestCase("03:00", true)]
    [TestCase("06:59", true)]
    [TestCase("07:00", false)]
    public void Quiet_window_edges(string time, bool expectedQuiet)
    {
        OwnerNotificationSchedule
            .IsQuiet(TimeOnly.Parse(time), OwnerNotificationRules.QuietStartHour, OwnerNotificationRules.QuietEndHour)
            .ShouldBe(expectedQuiet);
    }

    [Test]
    public void The_owner_numbers_are_22_to_7_and_two_hours()
    {
        OwnerNotificationRules.QuietStartHour.ShouldBe(22);
        OwnerNotificationRules.QuietEndHour.ShouldBe(7);
        OwnerNotificationRules.MinHoursBetweenMessages.ShouldBe(2);
    }

    [Test]
    public void The_cap_alone_allows_a_first_message_and_one_exactly_two_hours_after_the_last()
    {
        OwnerNotificationSchedule.CapAllows(Now, null, OwnerNotificationRules.MinHoursBetweenMessages).ShouldBeTrue();
        OwnerNotificationSchedule.CapAllows(Now, Now.AddHours(-2), OwnerNotificationRules.MinHoursBetweenMessages).ShouldBeTrue();
        OwnerNotificationSchedule.CapAllows(Now, Now.AddHours(-2).AddSeconds(1), OwnerNotificationRules.MinHoursBetweenMessages).ShouldBeFalse();
    }

    [Test]
    public void No_send_within_two_hours_of_the_last()
    {
        MaySend(Daytime, Now.AddHours(-2).AddSeconds(1), null).ShouldBeFalse();
    }

    [Test]
    public void Send_exactly_two_hours_after_the_last()
    {
        MaySend(Daytime, Now.AddHours(-2), null).ShouldBeTrue();
    }

    [Test]
    public void Next_attempt_in_the_future_blocks()
    {
        MaySend(Daytime, null, Now.AddSeconds(1)).ShouldBeFalse();
    }

    [Test]
    public void Next_attempt_that_has_come_does_not_block()
    {
        MaySend(Daytime, null, Now).ShouldBeTrue();
    }

    [Test]
    public void First_message_ever_may_go()
    {
        MaySend(Daytime, null, null).ShouldBeTrue();
    }

    [Test]
    public void Quiet_hours_block_even_when_the_cap_is_long_over()
    {
        MaySend(new TimeOnly(23, 30), Now.AddDays(-1), null).ShouldBeFalse();
    }
}
