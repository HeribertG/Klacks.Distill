// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Holds the audit of the assistant's actions in memory for the action tests, without the retention boundary; FailAddWith makes
/// every add throw, as a database that refuses the audit row would.
/// </summary>
internal sealed class FakeAssistantActionLog : IAssistantActionLogRepository
{
    internal List<AssistantActionLogEntry> Entries { get; } = [];

    internal Exception? FailAddWith { get; set; }

    public Task AddAsync(AssistantActionLogEntry entry, CancellationToken cancellationToken)
    {
        if (FailAddWith is not null)
        {
            return Task.FromException(FailAddWith);
        }

        Entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task<AssistantActionLogEntry?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Entries.FirstOrDefault(entry => entry.Id == id));

    public Task<bool> AddUndoAsync(Guid undoneId, AssistantActionLogEntry undo, CancellationToken cancellationToken)
    {
        var undone = Entries.FirstOrDefault(entry => entry.Id == undoneId);
        if (undone is null || undone.UndoneBy is not null)
        {
            return Task.FromResult(false);
        }

        undone.UndoneBy = undo.Id;
        Entries.Add(undo);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<AssistantActionLogEntry>> ListAsync(int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AssistantActionLogEntry>>(Entries.OrderByDescending(entry => entry.CreatedUtc).Take(take).ToList());

    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken) => Task.FromResult(0);
}
