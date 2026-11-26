// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// One counter for the whole process (there is one owner). Registered as a singleton; a restart clears it.
/// </summary>
/// <param name="timeProvider">Current time</param>
public sealed class InMemoryLoginThrottle(TimeProvider timeProvider) : ILoginThrottle
{
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(LoginThrottleDefaults.LockoutMinutes);

    private readonly Lock _gate = new();
    private int _failures;
    private DateTimeOffset? _lockedUntil;

    public TimeSpan? TryReserve()
    {
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            if (_lockedUntil is { } until)
            {
                if (until > now)
                {
                    return until - now;
                }

                _lockedUntil = null;
                _failures = 0;
            }

            _failures++;
            if (_failures >= LoginThrottleDefaults.MaxFailedAttempts)
            {
                _lockedUntil = now + Lockout;
            }

            return null;
        }
    }

    public void Succeeded()
    {
        lock (_gate)
        {
            _failures = 0;
            _lockedUntil = null;
        }
    }
}
