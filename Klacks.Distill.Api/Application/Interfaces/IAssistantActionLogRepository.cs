// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the audit of the assistant's actions. An entry is expired when it is at or before "now minus the audit
/// retention days"; reads return only the others and the sweep deletes exactly the expired ones.
/// </summary>
public interface IAssistantActionLogRepository
{
    Task AddAsync(AssistantActionLogEntry entry, CancellationToken cancellationToken);

    /// <summary>
    /// The entry with this id, or null when there is none or it has expired.
    /// </summary>
    Task<AssistantActionLogEntry?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the undo entry and marks the entry it undoes, in one transaction, only when that entry has not been undone yet. Returns
    /// false (and stores nothing) when it was.
    /// </summary>
    Task<bool> AddUndoAsync(Guid undoneId, AssistantActionLogEntry undo, CancellationToken cancellationToken);

    /// <summary>
    /// The entries within the retention time, newest first, at most <paramref name="take"/>.
    /// </summary>
    Task<IReadOnlyList<AssistantActionLogEntry>> ListAsync(int take, CancellationToken cancellationToken);

    Task<int> DeleteExpiredAsync(CancellationToken cancellationToken);
}
