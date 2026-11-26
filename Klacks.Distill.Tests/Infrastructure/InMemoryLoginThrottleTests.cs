// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class InMemoryLoginThrottleTests
{
    private const int ParallelAttempts = 50;

    private static readonly DateTimeOffset Start = new(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(LoginThrottleDefaults.LockoutMinutes);

    private AdjustableTimeProvider _time = null!;
    private InMemoryLoginThrottle _throttle = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new AdjustableTimeProvider(Start);
        _throttle = new InMemoryLoginThrottle(_time);
    }

    [Test]
    public void The_allowed_number_of_attempts_goes_ahead_and_the_next_one_is_locked_for_the_lockout()
    {
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            _throttle.TryReserve().ShouldBeNull();
        }

        _throttle.TryReserve().ShouldBe(Lockout);
    }

    [Test]
    public void A_success_clears_the_count()
    {
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts - 1; attempt++)
        {
            _throttle.TryReserve();
        }

        _throttle.Succeeded();

        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            _throttle.TryReserve().ShouldBeNull();
        }
    }

    [Test]
    public void The_lock_shrinks_with_time_and_ends_after_the_lockout()
    {
        LockOut();

        _time.Advance(TimeSpan.FromMinutes(1));
        _throttle.TryReserve().ShouldBe(Lockout - TimeSpan.FromMinutes(1));

        _time.Advance(Lockout);
        _throttle.TryReserve().ShouldBeNull();
    }

    [Test]
    public void A_successful_last_allowed_attempt_lifts_the_lock()
    {
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            _throttle.TryReserve();
        }

        _throttle.Succeeded();

        _throttle.TryReserve().ShouldBeNull();
    }

    [Test]
    public async Task Parallel_attempts_never_get_more_than_the_allowed_number_through()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, ParallelAttempts).Select(_ => Task.Run(() => _throttle.TryReserve())));

        results.Count(result => result is null).ShouldBe(LoginThrottleDefaults.MaxFailedAttempts);
    }

    private void LockOut()
    {
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            _throttle.TryReserve();
        }
    }
}
