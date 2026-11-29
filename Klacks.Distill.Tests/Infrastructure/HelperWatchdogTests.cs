// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class HelperWatchdogTests
{
    private static readonly DateTime Start = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_heartbeat_is_missing_after_three_minutes_without_one_counted_from_the_start()
    {
        HelperWatchdog.HeartbeatMissing(Start.AddSeconds(179), Start, null).ShouldBeFalse();
        HelperWatchdog.HeartbeatMissing(Start.AddSeconds(180), Start, null).ShouldBeTrue();
        HelperWatchdog.HeartbeatMissing(Start.AddSeconds(300), Start, Start.AddSeconds(200)).ShouldBeFalse();
    }

    [Test]
    public void Connected_without_traffic_for_ten_minutes_is_stale_and_disconnected_is_not()
    {
        HelperWatchdog.TrafficStale(Start.AddMinutes(10), connected: true, lastServerTrafficUtc: Start).ShouldBeTrue();
        HelperWatchdog.TrafficStale(Start.AddMinutes(9), connected: true, lastServerTrafficUtc: Start).ShouldBeFalse();
        HelperWatchdog.TrafficStale(Start.AddMinutes(30), connected: false, lastServerTrafficUtc: Start).ShouldBeFalse();
        HelperWatchdog.TrafficStale(Start.AddMinutes(30), connected: true, lastServerTrafficUtc: null).ShouldBeFalse();
    }

    [Test]
    public void A_second_stale_connection_within_an_hour_asks_for_a_restart()
    {
        HelperWatchdog.RestartInsteadOfReconnect(Start.AddMinutes(59), Start).ShouldBeTrue();
        HelperWatchdog.RestartInsteadOfReconnect(Start.AddMinutes(61), Start).ShouldBeFalse();
        HelperWatchdog.RestartInsteadOfReconnect(Start, null).ShouldBeFalse();
    }
}
