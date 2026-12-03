// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The earliest time the schedule lets a message go (quiet hours, the two-hour cap and the retry time together), on a wall clock
/// one hour ahead of UTC like Zurich in winter. Null means a message may go now.
/// </summary>
[TestFixture]
public class OwnerNotificationNextAllowedTests
{
    private static readonly TimeSpan WallClockAhead = TimeSpan.FromHours(1);

    private static DateTime At(int day, int hour, int minute) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Utc);

    private static DateTime? Next(DateTime nowUtc, DateTime? lastSentUtc = null, DateTime? nextAttemptUtc = null) =>
        OwnerNotificationSchedule.NextAllowedUtc(
            nowUtc,
            DateTime.SpecifyKind(nowUtc + WallClockAhead, DateTimeKind.Unspecified),
            lastSentUtc,
            nextAttemptUtc,
            OwnerNotificationRules.QuietStartHour,
            OwnerNotificationRules.QuietEndHour,
            OwnerNotificationRules.MinHoursBetweenMessages);

    [Test]
    public void By_day_with_nothing_pending_a_message_may_go_now()
    {
        Next(At(2, 12, 0)).ShouldBeNull();
    }

    [Test]
    public void The_cap_waits_two_hours_after_the_last_message()
    {
        Next(At(2, 12, 0), lastSentUtc: At(2, 11, 0)).ShouldBe(At(2, 13, 0));
    }

    [Test]
    public void The_cap_ends_exactly_now_and_a_message_may_go()
    {
        Next(At(2, 13, 0), lastSentUtc: At(2, 11, 0)).ShouldBeNull();
    }

    [Test]
    public void A_later_retry_time_wins_over_the_cap()
    {
        Next(At(2, 12, 0), lastSentUtc: At(2, 11, 0), nextAttemptUtc: At(2, 12, 30)).ShouldBe(At(2, 13, 0));
        Next(At(2, 12, 0), lastSentUtc: At(2, 10, 30), nextAttemptUtc: At(2, 12, 30)).ShouldBe(At(2, 12, 30));
    }

    [Test]
    public void In_the_evening_quiet_hours_it_waits_until_seven_the_next_morning()
    {
        Next(At(2, 21, 30)).ShouldBe(At(3, 6, 0));
    }

    [Test]
    public void In_the_early_morning_quiet_hours_it_waits_until_seven_the_same_morning()
    {
        Next(At(3, 2, 0)).ShouldBe(At(3, 6, 0));
    }

    [Test]
    public void At_seven_exactly_a_message_may_go()
    {
        Next(At(3, 6, 0)).ShouldBeNull();
    }

    [Test]
    public void A_cap_that_ends_inside_the_quiet_hours_waits_for_the_morning()
    {
        Next(At(2, 19, 30), lastSentUtc: At(2, 19, 0)).ShouldBe(At(3, 6, 0));
    }

    [Test]
    public void The_result_is_utc()
    {
        Next(At(2, 21, 30))!.Value.Kind.ShouldBe(DateTimeKind.Utc);
    }
}
