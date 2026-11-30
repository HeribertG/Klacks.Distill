// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Counts LLM tokens per day. A write is one statement that inserts the day's row or adds to it (an upsert): it commits immediately,
/// tracks no entity (so a refused write leaves nothing behind in the shared context that a later save of a note would send again) and
/// always reaches the database, also for 0 tokens, which makes it usable as the probe of <c>UsageRecordingBreaker</c>. A refused write
/// (an update refusal, a database error, or the execution strategy's wrapper around one: Npgsql reports a transient state such as a
/// full disk that way) becomes a <see cref="UsageStorageException"/> around the database's exception, so the application layer never
/// handles an EF Core or Npgsql type. A negative count is written as 0 and each column is capped at <see cref="int.MaxValue"/>
/// (<see cref="TokenCount"/>), so no reported number lowers the day or makes the write fail.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class LlmUsageRepository(DistillDbContext context) : ILlmUsageRepository
{
    public async Task<int> GetTotalTokensAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var usage = await context.LlmUsageDays.AsNoTracking().FirstOrDefaultAsync(entry => entry.Day == day, cancellationToken);
        return usage is null ? 0 : TokenCount.Sum(usage.InputTokens, usage.OutputTokens);
    }

    public async Task<int> GetWebSearchCountAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var usage = await context.LlmUsageDays.AsNoTracking().FirstOrDefaultAsync(entry => entry.Day == day, cancellationToken);
        return usage?.WebSearches ?? 0;
    }

    public Task AddAsync(DateOnly day, int inputTokens, int outputTokens, CancellationToken cancellationToken) =>
        UpsertAsync(day, inputTokens, outputTokens, 0, cancellationToken);

    public Task AddWebSearchAsync(DateOnly day, int inputTokens, int outputTokens, CancellationToken cancellationToken) =>
        UpsertAsync(day, inputTokens, outputTokens, 1, cancellationToken);

    private async Task UpsertAsync(DateOnly day, int inputTokens, int outputTokens, int webSearches, CancellationToken cancellationToken)
    {
        var input = TokenCount.Sum(inputTokens);
        var output = TokenCount.Sum(outputTokens);
        const int cap = int.MaxValue;
        try
        {
            await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO llm_usage_day (day, input_tokens, output_tokens, web_searches) VALUES ({day}, {input}, {output}, {webSearches})
                ON CONFLICT (day) DO UPDATE SET
                    input_tokens = LEAST(llm_usage_day.input_tokens::bigint + excluded.input_tokens, {cap})::integer,
                    output_tokens = LEAST(llm_usage_day.output_tokens::bigint + excluded.output_tokens, {cap})::integer,
                    web_searches = LEAST(llm_usage_day.web_searches::bigint + excluded.web_searches, {cap})::integer
                """,
                cancellationToken);
        }
        catch (Exception exception) when (IsDatabaseRefusal(exception))
        {
            throw new UsageStorageException(exception);
        }
    }

    private static bool IsDatabaseRefusal(Exception exception) =>
        exception is DbUpdateException or DbException
        || exception is InvalidOperationException { InnerException: DbUpdateException or DbException };
}
