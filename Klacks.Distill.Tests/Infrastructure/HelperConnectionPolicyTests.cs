// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class HelperConnectionPolicyTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void Signal_always_stays_connected()
    {
        HelperConnectionPolicy.StaysConnected(HelperNetwork.Signal, Now, null).ShouldBeTrue();
    }

    [Test]
    public void Whatsapp_drains_except_during_the_stay_after_a_link()
    {
        HelperConnectionPolicy.StaysConnected(HelperNetwork.WhatsApp, Now, null).ShouldBeFalse();
        HelperConnectionPolicy.StaysConnected(HelperNetwork.WhatsApp, Now, Now.AddMinutes(1)).ShouldBeTrue();
        HelperConnectionPolicy.StaysConnected(HelperNetwork.WhatsApp, Now, Now).ShouldBeFalse();
    }

    [Test]
    public void The_next_drain_is_the_interval_after_the_last_one_and_the_first_is_now()
    {
        HelperConnectionPolicy.NextDrainUtc(null, Now, 15).ShouldBe(Now);
        HelperConnectionPolicy.NextDrainUtc(Now, Now.AddMinutes(3), 15).ShouldBe(Now.AddMinutes(15));
    }

    [Test]
    public void Three_incomplete_drains_in_a_row_mean_unreachable_and_a_complete_one_resets()
    {
        var policy = new HelperConnectionPolicy();
        policy.DrainEnded(false).ShouldBeFalse();
        policy.DrainEnded(false).ShouldBeFalse();
        policy.DrainEnded(true).ShouldBeFalse();
        policy.DrainEnded(false).ShouldBeFalse();
        policy.DrainEnded(false).ShouldBeFalse();
        policy.DrainEnded(false).ShouldBeTrue();
    }
}
