// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the model update log. An add commits the new rows and then removes, in one statement, every row that is not among the
/// newest ones to keep (ordered by sync time, then id).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class LlmModelSyncLogRepository(DistillDbContext context) : ILlmModelSyncLogRepository
{
    public async Task AddAsync(IReadOnlyCollection<LlmModelSyncLog> logs, int keepNewest, CancellationToken cancellationToken)
    {
        if (logs.Count > 0)
        {
            context.LlmModelSyncLogs.AddRange(logs);
            await context.SaveChangesAsync(cancellationToken);
        }

        var kept = context.LlmModelSyncLogs
            .OrderByDescending(log => log.SyncedUtc)
            .ThenByDescending(log => log.Id)
            .Take(keepNewest)
            .Select(log => log.Id);
        await context.LlmModelSyncLogs.Where(log => !kept.Contains(log.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    public Task<List<LlmModelSyncLog>> ListNewestAsync(int limit, CancellationToken cancellationToken) =>
        context.LlmModelSyncLogs.AsNoTracking()
            .OrderByDescending(log => log.SyncedUtc)
            .ThenByDescending(log => log.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
}
