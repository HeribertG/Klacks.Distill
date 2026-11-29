// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Runs the retention purge once after every pass, inside the same run gate, and adds its counters to the pass result. The pass
/// itself is complete before the purge starts, so a failing purge (caught here, logged by exception type only) can never stop mail
/// from being read. A cancellation during the purge after a completed pass stops the purge and returns the pass result with the purge
/// counters at zero (batches the purge committed before are not counted). After a failed pass the purge still runs, so a pass that
/// fails on every run cannot keep notes beyond their 90 days; the pass exception then reaches the caller unchanged, and a failure or a
/// cancellation of that purge never replaces it (a failure is logged by exception type). After a cancelled pass the purge does not run.
/// </summary>
/// <param name="inner">The real pipeline</param>
/// <param name="purge">The retention purge; does nothing while its switch is off</param>
/// <param name="logger">Logs a failed purge by exception type</param>
public sealed class PurgingPipeline(IDistillPipeline inner, NotePurgeService purge, ILogger<PurgingPipeline> logger) : IDistillPipeline
{
    public async Task<PipelineRunResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        PipelineRunResult result;
        try
        {
            result = await inner.RunOnceAsync(cancellationToken);
        }
        catch (Exception exception) when (!IsCancellation(exception, cancellationToken))
        {
            await TryPurgeAsync(cancellationToken);
            throw;
        }

        var purged = await TryPurgeAsync(cancellationToken);
        return result with
        {
            NotesPurged = purged.NotesDeleted,
            ReferencesRemoved = purged.ReferencesRemoved,
            ReferencesBared = purged.ReferencesBared,
        };
    }

    private async Task<NotePurgeResult> TryPurgeAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await purge.PurgeAsync(cancellationToken);
        }
        catch (Exception exception) when (IsCancellation(exception, cancellationToken))
        {
            return NotePurgeResult.None;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The note purge failed ({ExceptionType}); the pass itself is unaffected", exception.GetType().Name);
            return NotePurgeResult.None;
        }
    }

    private static bool IsCancellation(Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
}
