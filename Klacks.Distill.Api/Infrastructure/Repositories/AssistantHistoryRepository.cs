// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the assistant history. A message is expired when it is at or before "now minus the retention days"; a read returns only
/// the others, and the sweep deletes exactly the expired ones, so both use one boundary.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="timeProvider">Names now, from which the retention boundary is counted</param>
public sealed class AssistantHistoryRepository(DistillDbContext context, TimeProvider timeProvider) : IAssistantHistoryRepository
{
    public async Task AddAsync(IReadOnlyList<AssistantMessage> messages, CancellationToken cancellationToken)
    {
        context.AssistantMessages.AddRange(messages);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AssistantMessage>> ListAsync(int take, CancellationToken cancellationToken)
    {
        var boundary = Boundary();
        var newest = await context.AssistantMessages.AsNoTracking()
            .Where(message => message.CreatedUtc > boundary)
            .OrderByDescending(message => message.CreatedUtc).ThenByDescending(message => message.Id)
            .Take(Math.Max(take, 0))
            .ToListAsync(cancellationToken);
        newest.Reverse();
        return newest;
    }

    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var boundary = Boundary();
        return context.AssistantMessages.Where(message => message.CreatedUtc <= boundary).ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> DeleteAllAsync(CancellationToken cancellationToken) =>
        context.AssistantMessages.ExecuteDeleteAsync(cancellationToken);

    private DateTime Boundary() =>
        timeProvider.GetUtcNow().UtcDateTime - TimeSpan.FromDays(AssistantDefaults.HistoryRetentionDays);
}
