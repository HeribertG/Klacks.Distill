// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The owner's facts on notes and the counts by state. Every write commits on its own and touches only its own column.
/// </summary>
public interface INoteStateRepository
{
    /// <summary>
    /// Sets one fact of the note of a message reference (<paramref name="setUtc"/> given; a time stored earlier is kept) or clears it
    /// (<paramref name="setUtc"/> null). Returns false when no note belongs to that reference.
    /// </summary>
    Task<bool> SetFactAsync(Guid messageRefId, NoteFact fact, DateTime? setUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Reopens the note of a message reference: clears "done" and, when its message was read, moved, deleted or answered in its source, also sets "kept
    /// open" (a time stored earlier is kept), so the note goes back to Open instead of staying under Done as read, moved or deleted. One
    /// UPDATE. Returns false when no note belongs to that reference.
    /// </summary>
    Task<bool> ReopenAsync(Guid messageRefId, DateTime keptOpenUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Counts the notes that match the selection and were created up to <paramref name="listedAtUtc"/> in each state, all from one
    /// snapshot, and returns that list time with them and the digest of the Open and of the stepped-back set.
    /// With <paramref name="hideExpired"/>, a note whose <c>expires_utc</c> is at or before <paramref name="listedAtUtc"/> is left out,
    /// as the list leaves it out while the retention purge is on.
    /// </summary>
    Task<NoteStateCounts> CountByStateAsync(
        NoteSelection selection, DateTime listedAtUtc, CancellationToken cancellationToken, bool hideExpired = false);

    /// <summary>
    /// Marks done every note that matches the selection in the given tab and was created up to <paramref name="listedAtUtc"/>, in one
    /// snapshot: when the number of such notes differs from <paramref name="shownCount"/>, their digest differs from
    /// <paramref name="shownDigest"/>, or another write changes or removes one of these notes meanwhile, nothing is marked and the
    /// result says the list changed. A note created after the list time or written after the snapshot is never marked.
    /// With <paramref name="hideExpired"/>, a note whose <c>expires_utc</c> is at or before <paramref name="listedAtUtc"/> is left out,
    /// as the list leaves it out while the retention purge is on.
    /// </summary>
    Task<MarkShownNotesDoneOutcome> MarkShownDoneAsync(
        NoteSelection selection, NoteStateFilter state, int shownCount, string shownDigest, DateTime listedAtUtc, DateTime doneUtc,
        CancellationToken cancellationToken, bool hideExpired = false);
}
