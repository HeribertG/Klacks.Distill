// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the owner's sender block rules. Every write commits at once; a hit is counted with one UPDATE that adds one in the database,
/// so two passes never lose a count.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SenderBlockRuleRepository(DistillDbContext context) : ISenderBlockRuleRepository
{
    public async Task<IReadOnlyList<SenderBlockRule>> ListAsync(CancellationToken cancellationToken) =>
        await context.SenderBlockRules.AsNoTracking()
            .OrderByDescending(rule => rule.CreatedUtc)
            .ThenBy(rule => rule.Id)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(SenderBlockRule rule, CancellationToken cancellationToken)
    {
        context.SenderBlockRules.Add(rule);
        await context.SaveChangesAsync(cancellationToken);
        context.Entry(rule).State = EntityState.Detached;
    }

    public async Task<bool> UpdateSubjectPhraseAsync(Guid id, string? subjectPhrase, CancellationToken cancellationToken) =>
        await context.SenderBlockRules
            .Where(rule => rule.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(rule => rule.SubjectPhrase, subjectPhrase), cancellationToken) == 1;

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await context.SenderBlockRules.Where(rule => rule.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;

    public Task RecordHitAsync(Guid id, DateTime hitUtc, CancellationToken cancellationToken) =>
        context.SenderBlockRules
            .Where(rule => rule.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(rule => rule.HitCount, rule => rule.HitCount + 1)
                    .SetProperty(rule => rule.LastHitUtc, hitUtc),
                cancellationToken);
}
