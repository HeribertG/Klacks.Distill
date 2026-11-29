// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Runs the retention purge once after every pass, inside the same run gate, and adds its counters to the pass result. The pass
/// itself is complete before the purge starts, so a failing purge (caught here, logged by exception type only) can never stop mail
/// from being read; a cancellation is not swallowed. A failing pass reaches the caller without a purge.
/// </summary>
/// <param name="inner">The real pipeline</param>
/// <param name="purge">The retention purge; does nothing while its switch is off</param>
/// <param name="logger">Logs a failed purge by exception type</param>
public sealed class PurgingPipeline(IDistillPipeline inner, NotePurgeService purge, ILogger<PurgingPipeline> logger) : IDistillPipeline
{
    public async Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        var result = await inner.RunOnceAsync(cancellationToken);
        try
        {
            var purged = await purge.PurgeAsync(cancellationToken);
            return result with
            {
                NotesPurged = purged.NotesDeleted,
                ReferencesRemoved = purged.ReferencesRemoved,
                ReferencesBared = purged.ReferencesBared,
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The note purge failed ({ExceptionType}); the pass itself is complete", exception.GetType().Name);
            return result;
        }
    }
}
