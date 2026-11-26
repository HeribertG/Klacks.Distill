// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Integration;

internal sealed class FixedClock(DateTime utcNow) : IDistillClock
{
    public DateTime UtcNow => utcNow;

    public DateOnly Today => DateOnly.FromDateTime(utcNow);
}
