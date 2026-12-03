// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the MCP call log. A row holds codes, sizes and times only; the count per token feeds the token list and the sweep removes
/// the rows older than the retention time.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class McpCallLogRepository(DistillDbContext context) : IMcpCallLogRepository
{
    public async Task AddAsync(McpCallLogEntry entry, CancellationToken cancellationToken)
    {
        context.McpCallLog.Add(entry);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountPerTokenSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken) =>
        await context.McpCallLog.AsNoTracking()
            .Where(entry => entry.TokenId != null && entry.OccurredUtc >= sinceUtc)
            .GroupBy(entry => entry.TokenId!.Value)
            .Select(group => new { TokenId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.TokenId, row => row.Count, cancellationToken);

    public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.McpCallLog.Where(entry => entry.OccurredUtc < cutoffUtc).ExecuteDeleteAsync(cancellationToken);
}
