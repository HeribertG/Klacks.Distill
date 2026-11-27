// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A clock a test sets between passes, so a later pass runs at a later time.
/// </summary>
/// <param name="utcNow">The time the clock starts at</param>
internal sealed class MovableClock(DateTime utcNow) : IDistillClock
{
    public DateTime UtcNow { get; set; } = utcNow;

    public DateOnly Today => DateOnly.FromDateTime(UtcNow);
}
