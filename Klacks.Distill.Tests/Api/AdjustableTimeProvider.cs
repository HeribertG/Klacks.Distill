// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// A clock the test moves forward by hand, so token lifetimes, polling intervals and code expiry can be tested without waiting. Reads
/// and moves are locked, so a test may move it while requests of the application read it.
/// </summary>
/// <param name="start">The first "now"</param>
internal sealed class AdjustableTimeProvider(DateTimeOffset start) : TimeProvider
{
    private readonly Lock _gate = new();
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    internal void Advance(TimeSpan duration)
    {
        lock (_gate)
        {
            _now += duration;
        }
    }
}
