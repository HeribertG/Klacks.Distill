// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The retention purge: every note is deleted 90 days after it was written. Does nothing while
/// <see cref="DistillOptions.NotePurgeEnabled"/> is off (it is on by default). A run takes the references whose note expired
/// (<c>expires_utc</c> at or before the clock's now), then, with the room left in the batch, the references without a note that are
/// due: a mail reference older than the retention period by its own creation time (waiting, failed and bulk references), a chat
/// reference once its message is older than the retention floor. <see cref="NotePurgeRule"/> decides per reference with the floor of
/// this run: removed (with its note and its Message-ID), bare (a mail reference beyond its mailbox position: ids and times only), or
/// only its note deleted (a chat reference whose message is not yet older than the floor). It works in batches until nothing is due or
/// the cap of batches is reached, pausing between two full batches, and at the end removes the bare mail references the mailbox
/// position has passed meanwhile: it pages through the bare references, oldest first, until it has a batch of removable ones, the
/// list ends or the cap of pages (the cap of batches) is reached, so bare references the position has not passed yet block the ones
/// behind them only when they fill all of those pages. The log carries counts only, and only when something was done.
/// </summary>
/// <param name="repository">Selects what is due and applies a batch</param>
/// <param name="clock">UTC now; the one clock of the installation</param>
/// <param name="options">The switch</param>
/// <param name="logger">Logs counts</param>
/// <param name="batchSize">References per batch</param>
/// <param name="maxBatches">Most batches in one run</param>
/// <param name="batchPause">Pause between two full batches; the default of <see cref="NotePurgeDefaults"/> when not given</param>
public sealed class NotePurgeService(
    IMessagePurgeRepository repository,
    IDistillClock clock,
    IOptions<DistillOptions> options,
    ILogger<NotePurgeService> logger,
    int batchSize = NotePurgeDefaults.BatchSize,
    int maxBatches = NotePurgeDefaults.MaxBatchesPerPass,
    TimeSpan? batchPause = null)
{
    public async Task<NotePurgeResult> PurgeAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.NotePurgeEnabled)
        {
            return NotePurgeResult.None;
        }

        var nowUtc = clock.UtcNow;
        var floorUtc = RetentionFloor.Of(nowUtc, PipelineDefaults.NoteRetentionDays);
        var pause = batchPause ?? NotePurgeDefaults.BatchPause;
        var total = NotePurgeResult.None;
        var batches = 0;
        while (batches < maxBatches)
        {
            var due = await repository.ListWithExpiredNoteAsync(nowUtc, batchSize, cancellationToken);
            if (due.Count < batchSize)
            {
                due.AddRange(await repository.ListWaitingOlderThanAsync(floorUtc, batchSize - due.Count, cancellationToken));
            }

            if (due.Count == 0)
            {
                break;
            }

            total += await ApplyBatchAsync(due, floorUtc, cancellationToken);
            batches++;
            if (due.Count < batchSize)
            {
                break;
            }

            if (batches < maxBatches && pause > TimeSpan.Zero)
            {
                await Task.Delay(pause, cancellationToken);
            }
        }

        total += await RemovePassedBareMailAsync(floorUtc, cancellationToken);
        if (!total.IsEmpty)
        {
            logger.LogInformation(
                "Note purge: {NotesDeleted} notes deleted, {ReferencesRemoved} references removed, {ReferencesBared} references bared in {Batches} batches",
                total.NotesDeleted, total.ReferencesRemoved, total.ReferencesBared, batches);
        }

        return total;
    }

    private async Task<NotePurgeResult> ApplyBatchAsync(
        IReadOnlyList<PurgeCandidate> due, DateTime floorUtc, CancellationToken cancellationToken)
    {
        var removeIds = new List<Guid>();
        var bareIds = new List<Guid>();
        var noteOnlyIds = new List<Guid>();
        foreach (var candidate in due)
        {
            var target = NotePurgeRule.ActionFor(candidate, floorUtc) switch
            {
                PurgeAction.Remove => removeIds,
                PurgeAction.Bare => bareIds,
                _ => noteOnlyIds,
            };
            target.Add(candidate.MessageRefId);
        }

        await repository.ApplyAsync(removeIds, bareIds, noteOnlyIds, cancellationToken);
        return new NotePurgeResult(due.Count(candidate => candidate.HasNote), removeIds.Count, bareIds.Count);
    }

    private async Task<NotePurgeResult> RemovePassedBareMailAsync(DateTime floorUtc, CancellationToken cancellationToken)
    {
        var removeIds = new List<Guid>();
        for (var page = 0; page < maxBatches && removeIds.Count < batchSize; page++)
        {
            var bare = await repository.ListBareMailAsync(page * batchSize, batchSize, cancellationToken);
            removeIds.AddRange(bare
                .Where(candidate => NotePurgeRule.ActionFor(candidate, floorUtc) == PurgeAction.Remove)
                .Select(candidate => candidate.MessageRefId));
            if (bare.Count < batchSize)
            {
                break;
            }
        }

        if (removeIds.Count == 0)
        {
            return NotePurgeResult.None;
        }

        await repository.ApplyAsync(removeIds, [], [], cancellationToken);
        return new NotePurgeResult(0, removeIds.Count, 0);
    }
}
