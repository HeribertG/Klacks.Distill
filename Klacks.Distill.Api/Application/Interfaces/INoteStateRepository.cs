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
    /// Counts the notes that match the selection in each state, all from one snapshot.
    /// </summary>
    Task<NoteStateCounts> CountByStateAsync(NoteSelection selection, CancellationToken cancellationToken);

    /// <summary>
    /// Marks done every note that matches the selection in the given tab, in one snapshot: when the number that matches differs from
    /// <paramref name="shownCount"/>, or another write changes or removes one of these notes meanwhile, nothing is marked and the
    /// result says the list changed. A note written after the snapshot is never marked.
    /// </summary>
    Task<MarkShownNotesDoneOutcome> MarkShownDoneAsync(
        NoteSelection selection, NoteStateFilter state, int shownCount, DateTime doneUtc, CancellationToken cancellationToken);
}
