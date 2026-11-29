// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Design D7: after an unexpected exit, start again after 2 s, 4 s, 8 s … up to 5 minutes; a run of
/// <see cref="LinkedDeviceDefaults.HealthyResetMinutes"/> minutes without a crash resets the back-off; the
/// <see cref="LinkedDeviceDefaults.CrashLimit"/>th crash within <see cref="LinkedDeviceDefaults.CrashWindowMinutes"/> minutes gives up
/// until <see cref="Reset"/> («Erneut versuchen» or a Distill restart). A session that ended because Distill could not handle a line
/// (<see cref="DistillFailed"/>, Distill's own fault, for example its database) backs off the same way but never counts toward the
/// crash limit. Pure; the caller passes the times. Not thread-safe: one per account, used under the supervisor's slot gate.
/// </summary>
public sealed class HelperRestartPolicy
{
    private const double BackoffFactor = 2;

    private readonly List<DateTime> _crashes = [];
    private int _exponent;
    private DateTime? _startedUtc;

    public void Started(DateTime nowUtc) => _startedUtc = nowUtc;

    public HelperRestartDecision Crashed(DateTime nowUtc)
    {
        _crashes.Add(nowUtc);
        _crashes.RemoveAll(crash => nowUtc - crash > TimeSpan.FromMinutes(LinkedDeviceDefaults.CrashWindowMinutes));
        return new HelperRestartDecision(_crashes.Count >= LinkedDeviceDefaults.CrashLimit, NextDelay(nowUtc));
    }

    public TimeSpan DistillFailed(DateTime nowUtc) => NextDelay(nowUtc);

    public void Reset()
    {
        _crashes.Clear();
        _exponent = 0;
        _startedUtc = null;
    }

    private TimeSpan NextDelay(DateTime nowUtc)
    {
        if (_startedUtc is { } started && nowUtc - started >= TimeSpan.FromMinutes(LinkedDeviceDefaults.HealthyResetMinutes))
        {
            _exponent = 0;
        }

        var seconds = Math.Min(
            LinkedDeviceDefaults.RestartBackoffFirstSeconds * Math.Pow(BackoffFactor, _exponent), LinkedDeviceDefaults.RestartBackoffMaxSeconds);
        _exponent++;
        return TimeSpan.FromSeconds(seconds);
    }
}
