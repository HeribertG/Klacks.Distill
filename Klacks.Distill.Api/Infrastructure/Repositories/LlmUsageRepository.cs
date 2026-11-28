// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Counts LLM tokens per day. Every write commits immediately; a refused write (an update refusal, a database error, or the execution
/// strategy's wrapper around one: Npgsql reports a transient state such as a full disk that way, not as an update refusal) becomes a <see cref="UsageStorageException"/> around the database's exception, so the application
/// layer never handles an EF Core or Npgsql type.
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
        try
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
        catch (Exception exception) when (IsDatabaseRefusal(exception))
        {
            throw new UsageStorageException(exception);
        }
    }

    private static bool IsDatabaseRefusal(Exception exception) =>
        exception is DbUpdateException or DbException || exception is InvalidOperationException { InnerException: DbUpdateException or DbException };
}
