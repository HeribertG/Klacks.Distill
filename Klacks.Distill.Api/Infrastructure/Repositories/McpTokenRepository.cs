// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the MCP access tokens. A lookup by hash returns only a token that is active by <see cref="McpAccessToken.ActiveAt"/>; a new
/// token is added only while fewer than the limit are active, counted by the same rule, and the count and the insert run in one
/// transaction under <see cref="McpTokenTableLock"/>, so two creations at the same moment cannot both pass the limit. A revocation writes
/// the time once and never deletes the row. The last use is written with a conditional update, at most once per interval.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class McpTokenRepository(DistillDbContext context) : IMcpTokenRepository
{
    public async Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(McpTokenTableLock.Sql, cancellationToken);
        if (await context.McpAccessTokens.CountAsync(McpAccessToken.ActiveAt(nowUtc), cancellationToken) >= maxActive)
        {
            return false;
        }

        context.McpAccessTokens.Add(token);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        context.McpAccessTokens.AsNoTracking()
            .Where(McpAccessToken.ActiveAt(nowUtc))
            .FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

    public async Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
        await context.McpAccessTokens
            .Where(token => token.Id == id && (token.LastUsedUtc == null || token.LastUsedUtc < touchedBeforeUtc))
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.LastUsedUtc, usedUtc), cancellationToken);

    public async Task<IReadOnlyList<McpAccessToken>> ListAsync(CancellationToken cancellationToken) =>
        await context.McpAccessTokens.AsNoTracking().OrderByDescending(token => token.CreatedUtc).ThenBy(token => token.Id).ToListAsync(cancellationToken);

    public async Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        var changed = await context.McpAccessTokens
            .Where(token => token.Id == id && token.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedUtc, revokedUtc), cancellationToken);
        return changed == 1 || await context.McpAccessTokens.AnyAsync(token => token.Id == id, cancellationToken);
    }
}
