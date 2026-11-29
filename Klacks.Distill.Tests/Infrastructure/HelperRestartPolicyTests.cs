// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class HelperRestartPolicyTests
{
    private static readonly DateTime Start = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void The_back_off_doubles_from_two_seconds_and_stops_growing_at_five_minutes()
    {
        var policy = new HelperRestartPolicy();
        var delays = new List<TimeSpan>();
        var now = Start;
        for (var crash = 0; crash < 5; crash++)
        {
            policy.Started(now);
            now = now.AddMinutes(20);
            delays.Add(policy.Crashed(now).Delay);
        }

        delays.ShouldBe([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(16), TimeSpan.FromSeconds(32)]);

        var capped = new HelperRestartPolicy();
        var last = TimeSpan.Zero;
        for (var crash = 0; crash < 12; crash++)
        {
            capped.Started(Start.AddHours(crash * 2));
            last = capped.Crashed(Start.AddHours(crash * 2).AddMinutes(1)).Delay;
        }

        last.ShouldBe(TimeSpan.FromMinutes(5));
    }

    [Test]
    public void Thirty_minutes_of_healthy_running_reset_the_back_off()
    {
        var policy = new HelperRestartPolicy();
        policy.Started(Start);
        policy.Crashed(Start.AddMinutes(1));
        policy.Started(Start.AddMinutes(2));
        policy.Crashed(Start.AddMinutes(3)).Delay.ShouldBe(TimeSpan.FromSeconds(4));

        policy.Started(Start.AddMinutes(4));
        policy.Crashed(Start.AddMinutes(4).AddMinutes(30)).Delay.ShouldBe(TimeSpan.FromSeconds(2));
    }

    [Test]
    public void Six_crashes_within_an_hour_give_up_and_five_do_not()
    {
        var policy = new HelperRestartPolicy();
        for (var crash = 0; crash < 5; crash++)
        {
            policy.Started(Start.AddMinutes(crash * 10));
            policy.Crashed(Start.AddMinutes(crash * 10 + 1)).GiveUp.ShouldBeFalse();
        }

        policy.Started(Start.AddMinutes(55));
        policy.Crashed(Start.AddMinutes(56)).GiveUp.ShouldBeTrue();
    }

    [Test]
    public void A_failure_of_distill_backs_off_up_to_five_minutes_and_never_counts_toward_the_crash_limit()
    {
        var policy = new HelperRestartPolicy();
        var delays = new List<TimeSpan>();
        for (var failure = 0; failure < 12; failure++)
        {
            policy.Started(Start.AddMinutes(failure));
            delays.Add(policy.DistillFailed(Start.AddMinutes(failure).AddSeconds(30)));
        }

        delays.Take(3).ShouldBe([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8)]);
        delays[^1].ShouldBe(TimeSpan.FromSeconds(LinkedDeviceDefaults.RestartBackoffMaxSeconds));
        for (var crash = 0; crash < LinkedDeviceDefaults.CrashLimit - 1; crash++)
        {
            policy.Started(Start.AddMinutes(20 + crash));
            policy.Crashed(Start.AddMinutes(20 + crash).AddSeconds(30)).GiveUp.ShouldBeFalse();
        }
    }

    [Test]
    public void Crashes_older_than_an_hour_do_not_count_and_a_reset_forgets_everything()
    {
        var policy = new HelperRestartPolicy();
        for (var crash = 0; crash < 5; crash++)
        {
            policy.Started(Start.AddMinutes(crash));
            policy.Crashed(Start.AddMinutes(crash).AddSeconds(30));
        }

        policy.Started(Start.AddMinutes(70));
        policy.Crashed(Start.AddMinutes(71)).GiveUp.ShouldBeFalse();

        policy.Reset();
        policy.Started(Start.AddMinutes(72));
        policy.Crashed(Start.AddMinutes(73)).Delay.ShouldBe(TimeSpan.FromSeconds(2));
    }
}
