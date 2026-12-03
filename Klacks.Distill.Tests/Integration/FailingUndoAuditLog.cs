// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The real audit repository, except that an undo fails after it has marked the entry and added its row, as a failing commit would:
/// what the undo wrote must then be rolled back with the inverse change.
/// </summary>
/// <param name="inner">The real repository on the scope's database context</param>
internal sealed class FailingUndoAuditLog(IAssistantActionLogRepository inner) : IAssistantActionLogRepository
{
    public Task AddAsync(AssistantActionLogEntry entry, CancellationToken cancellationToken) => inner.AddAsync(entry, cancellationToken);

    public Task<AssistantActionLogEntry?> FindAsync(Guid id, CancellationToken cancellationToken) => inner.FindAsync(id, cancellationToken);

    public async Task<bool> AddUndoAsync(Guid undoneId, AssistantActionLogEntry undo, CancellationToken cancellationToken)
    {
        await inner.AddUndoAsync(undoneId, undo, cancellationToken);
        throw new InvalidOperationException("undo audit refused");
    }

    public Task<IReadOnlyList<AssistantActionLogEntry>> ListAsync(int take, CancellationToken cancellationToken) =>
        inner.ListAsync(take, cancellationToken);

    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken) => inner.DeleteExpiredAsync(cancellationToken);
}
