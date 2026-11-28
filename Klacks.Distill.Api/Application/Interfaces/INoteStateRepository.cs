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
}
