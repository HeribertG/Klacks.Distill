// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// A clock the test moves forward by hand, so token lifetimes, polling intervals and code expiry can be tested without waiting.
/// </summary>
/// <param name="start">The first "now"</param>
internal sealed class AdjustableTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    internal void Advance(TimeSpan duration) => _now += duration;
}
