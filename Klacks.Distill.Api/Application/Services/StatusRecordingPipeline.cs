// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Wraps the pipeline so that every pass (timer, run request, background start) is recorded in the status store: running while it
/// runs, then completed with its counters, failed or cancelled. Exceptions still reach the caller unchanged.
/// </summary>
/// <param name="inner">The real pipeline</param>
/// <param name="store">Process-wide status record</param>
/// <param name="clock">Start and end times</param>
public sealed class StatusRecordingPipeline(IDistillPipeline inner, IPipelineStatusStore store, IDistillClock clock) : IDistillPipeline
{
    public async Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        var started = clock.UtcNow;
        store.Begin(started);
        try
        {
            var result = await inner.RunOnceAsync(cancellationToken);
            store.End(new PipelineLastPass(started, clock.UtcNow, PipelinePassOutcome.Completed, result));
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            store.End(new PipelineLastPass(started, clock.UtcNow, PipelinePassOutcome.Cancelled, null));
            throw;
        }
        catch
        {
            store.End(new PipelineLastPass(started, clock.UtcNow, PipelinePassOutcome.Failed, null));
            throw;
        }
    }
}
