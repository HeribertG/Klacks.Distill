// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Time;

/// <summary>
/// The one clock of the installation: UTC now, and "today" in the configured time zone.
/// </summary>
/// <param name="timeProvider">System clock, replaceable in tests</param>
/// <param name="options">Configured time zone id</param>
public sealed class DistillClock(TimeProvider timeProvider, IOptions<DistillOptions> options) : IDistillClock
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);

    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _zone).DateTime);
}
