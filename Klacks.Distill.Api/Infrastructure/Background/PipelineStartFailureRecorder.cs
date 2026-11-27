// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Writes a failed pass without counters into the status store, started and finished at the same moment. It takes its time from
/// the system clock and not from <see cref="IDistillClock"/>, because a clock that cannot be created is the typical cause. Registered
/// as a singleton.
/// </summary>
/// <param name="store">Process-wide status record</param>
/// <param name="timeProvider">Source of the time of the failure</param>
public sealed class PipelineStartFailureRecorder(IPipelineStatusStore store, TimeProvider timeProvider) : IPipelineStartFailureRecorder
{
    public void RecordFailure()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        store.End(new PipelineLastPass(now, now, PipelinePassOutcome.Failed, null));
    }
}
