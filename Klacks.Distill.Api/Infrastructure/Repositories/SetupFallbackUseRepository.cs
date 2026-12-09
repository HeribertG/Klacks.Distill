// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// The counter of fallback uses in the database. A use is counted in one upsert statement, so two uses at the same time both count
/// and nothing else the context tracks is saved with it. The list names the most used rows first.
/// </summary>
/// <param name="context">The database context</param>
public sealed class SetupFallbackUseRepository(DistillDbContext context) : ISetupFallbackUseRepository
{
    public async Task CountAsync(
        SourceKind kind, string playbookKey, string error, SetupFallbackReason reason, DateTime usedUtc, CancellationToken cancellationToken)
    {
        var kindValue = (int)kind;
        var reasonValue = (int)reason;
        const int cap = int.MaxValue;
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO setup_fallback_use (kind, playbook_key, error, reason, uses, last_used_utc)
            VALUES ({kindValue}, {playbookKey}, {error}, {reasonValue}, 1, {usedUtc})
            ON CONFLICT (kind, playbook_key, error, reason) DO UPDATE SET
                uses = LEAST(setup_fallback_use.uses::bigint + 1, {cap})::integer,
                last_used_utc = excluded.last_used_utc
            """,
            cancellationToken);
    }

    public async Task<IReadOnlyList<SetupFallbackUse>> ListAsync(CancellationToken cancellationToken) =>
        await context.SetupFallbackUses.AsNoTracking()
            .OrderByDescending(use => use.Uses).ThenBy(use => use.PlaybookKey).ThenBy(use => use.Error).ThenBy(use => use.Reason)
            .ToListAsync(cancellationToken);
}
