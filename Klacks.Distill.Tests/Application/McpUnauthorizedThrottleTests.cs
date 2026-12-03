// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The failure counter of the MCP sign-in: 20 failures in a window pass as 401, the 21st is throttled, another client is counted on its
/// own, and a new window begins a minute after the first failure. Ended windows are removed at most once per second, and a window that
/// ended but is not removed yet counts as none. The counter holds at most <see cref="McpDefaults.MaxThrottledClients"/> addresses: a new one is throttled while it is full, the known
/// ones are counted as before, and a new one is accepted again once windows end. Its string form prints a count, never an address.
/// </summary>
[TestFixture]
public class McpUnauthorizedThrottleTests
{
    private const string ClientA = "127.0.0.1";
    private const string ClientB = "10.0.0.7";

    private static readonly TimeSpan HalfPruneInterval = TimeSpan.FromSeconds(McpDefaults.ThrottlePruneIntervalSeconds) / 2;

    private AdjustableTimeProvider _clock = null!;
    private McpUnauthorizedThrottle _throttle = null!;

    [SetUp]
    public void SetUp()
    {
        _clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));
        _throttle = new McpUnauthorizedThrottle(_clock);
    }

    [Test]
    public void The_failure_after_the_twentieth_in_a_window_is_throttled()
    {
        for (var attempt = 0; attempt < McpDefaults.UnauthorizedFailuresPerWindow; attempt++)
        {
            _throttle.RegisterFailure(ClientA).ShouldBeFalse();
        }

        _throttle.RegisterFailure(ClientA).ShouldBeTrue();
        _throttle.RegisterFailure(ClientB).ShouldBeFalse();
    }

    [Test]
    public void A_new_window_begins_a_minute_after_the_first_failure()
    {
        for (var attempt = 0; attempt <= McpDefaults.UnauthorizedFailuresPerWindow; attempt++)
        {
            _throttle.RegisterFailure(ClientA);
        }

        _clock.Advance(TimeSpan.FromSeconds(McpDefaults.UnauthorizedWindowSeconds - 1));
        _throttle.RegisterFailure(ClientA).ShouldBeTrue();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _throttle.RegisterFailure(ClientA).ShouldBeFalse();
    }

    [Test]
    public void Ended_windows_are_removed_at_most_once_per_second_and_an_ended_one_counts_as_none_until_then()
    {
        for (var attempt = 0; attempt <= McpDefaults.UnauthorizedFailuresPerWindow; attempt++)
        {
            _throttle.RegisterFailure(ClientA);
        }

        _throttle.RegisterFailure(ClientB);
        _clock.Advance(TimeSpan.FromSeconds(McpDefaults.UnauthorizedWindowSeconds) - HalfPruneInterval);
        _throttle.RegisterFailure(ClientB);
        _clock.Advance(HalfPruneInterval);
        _throttle.RegisterFailure(ClientA).ShouldBeFalse();
        _throttle.ToString().ShouldContain("clients = 2");
        _clock.Advance(TimeSpan.FromSeconds(McpDefaults.ThrottlePruneIntervalSeconds));
        _throttle.RegisterFailure(ClientA).ShouldBeFalse();
        _throttle.ToString().ShouldContain("clients = 1");
    }

    [Test]
    public void A_new_address_is_throttled_while_the_counter_is_full_and_accepted_once_windows_end()
    {
        for (var client = 0; client < McpDefaults.MaxThrottledClients; client++)
        {
            _throttle.RegisterFailure($"client-{client}").ShouldBeFalse();
        }

        _throttle.RegisterFailure(ClientA).ShouldBeTrue();
        _throttle.RegisterFailure("client-0").ShouldBeFalse();
        _clock.Advance(TimeSpan.FromSeconds(McpDefaults.UnauthorizedWindowSeconds));
        _throttle.RegisterFailure(ClientA).ShouldBeFalse();
    }

    [Test]
    public void The_string_form_names_no_address()
    {
        _throttle.RegisterFailure(ClientB);

        _throttle.ToString().ShouldNotContain(ClientB);
    }
}
