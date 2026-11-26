// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Counts LLM tokens per day. Every write commits immediately.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class LlmUsageRepository(DistillDbContext context) : ILlmUsageRepository
{
    public async Task<int> GetTotalTokensAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var usage = await context.LlmUsageDays.AsNoTracking().FirstOrDefaultAsync(entry => entry.Day == day, cancellationToken);
        return usage is null ? 0 : usage.InputTokens + usage.OutputTokens;
    }

    public async Task AddAsync(DateOnly day, int inputTokens, int outputTokens, CancellationToken cancellationToken)
    {
        var usage = await context.LlmUsageDays.FirstOrDefaultAsync(entry => entry.Day == day, cancellationToken);
        if (usage is null)
        {
            usage = new LlmUsageDay { Day = day };
            context.LlmUsageDays.Add(usage);
        }

        usage.InputTokens += inputTokens;
        usage.OutputTokens += outputTokens;
        await context.SaveChangesAsync(cancellationToken);
    }
}
