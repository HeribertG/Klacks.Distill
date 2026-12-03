// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the audit of the assistant's actions. Reads and the sweep share one retention boundary; the undo mark is a conditional
/// update in the transaction that adds the undo entry, so two undos of one entry store one; inside an action transaction it uses that
/// one, so the inverse change, the mark and the undo entry commit together.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="timeProvider">Names now, from which the retention boundary is counted</param>
public sealed class AssistantActionLogRepository(DistillDbContext context, TimeProvider timeProvider) : IAssistantActionLogRepository
{
    private DbSet<AssistantActionLogEntry> Entries => context.Set<AssistantActionLogEntry>();

    public async Task AddAsync(AssistantActionLogEntry entry, CancellationToken cancellationToken)
    {
        var tracked = Entries.Add(entry);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            tracked.State = EntityState.Detached;
            throw;
        }
    }

    public Task<AssistantActionLogEntry?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var boundary = Boundary();
        return Entries.AsNoTracking().FirstOrDefaultAsync(entry => entry.Id == id && entry.CreatedUtc > boundary, cancellationToken);
    }

    public async Task<bool> AddUndoAsync(Guid undoneId, AssistantActionLogEntry undo, CancellationToken cancellationToken)
    {
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var marked = await Entries
            .Where(entry => entry.Id == undoneId && entry.UndoneBy == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(entry => entry.UndoneBy, undo.Id), cancellationToken);
        if (marked != 1)
        {
            return false;
        }

        Entries.Add(undo);
        await context.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return true;
    }

    public async Task<IReadOnlyList<AssistantActionLogEntry>> ListAsync(int take, CancellationToken cancellationToken)
    {
        var boundary = Boundary();
        return await Entries.AsNoTracking()
            .Where(entry => entry.CreatedUtc > boundary)
            .OrderByDescending(entry => entry.CreatedUtc).ThenByDescending(entry => entry.Id)
            .Take(Math.Max(take, 0))
            .ToListAsync(cancellationToken);
    }

    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var boundary = Boundary();
        return Entries.Where(entry => entry.CreatedUtc <= boundary).ExecuteDeleteAsync(cancellationToken);
    }

    private DateTime Boundary() =>
        timeProvider.GetUtcNow().UtcDateTime - TimeSpan.FromDays(AssistantActionDefaults.AuditRetentionDays);
}
