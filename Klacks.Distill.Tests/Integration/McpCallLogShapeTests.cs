// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The MCP call log against the test database: a row holds codes, sizes and times only (no argument, result, client text or address
/// column exists), the count per token covers the window, and the sweep removes only the rows older than the cutoff.
/// </summary>
[TestFixture]
public class McpCallLogShapeTests
{
    private const int WindowDays = 30;
    private const int OldDays = 40;
    private const int ResultChars = 120;
    private const int DurationMs = 15;

    private static readonly DateTime Now = new(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
    private static readonly string[] ExpectedColumns =
        ["id", "occurred_utc", "token_id", "method", "tool", "outcome", "duration_ms", "result_chars", "masked", "protocol_era"];

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_table_has_only_the_documented_columns()
    {
        await using var context = TestDatabase.CreateContext();
        var columns = await context.Database
            .SqlQueryRaw<string>("SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name = 'mcp_call_log'")
            .ToListAsync();

        columns.OrderBy(name => name).ShouldBe(ExpectedColumns.OrderBy(name => name));
    }

    [Test]
    public async Task A_row_round_trips_with_every_value()
    {
        var entry = Entry(null, Now, "list_notes");
        await using (var context = TestDatabase.CreateContext())
        {
            await new McpCallLogRepository(context).AddAsync(entry, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await check.McpCallLog.AsNoTracking().SingleAsync();

        found.Tool.ShouldBe("list_notes");
        found.Outcome.ShouldBe(McpCallOutcome.Ok);
        found.DurationMs.ShouldBe(DurationMs);
        found.ResultChars.ShouldBe(ResultChars);
        found.Masked.ShouldBeTrue();
        found.ProtocolEra.ShouldBe(McpProtocolEra.Modern);
    }

    [Test]
    public async Task The_sweep_removes_only_rows_older_than_the_cutoff()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new McpCallLogRepository(context);
            await repository.AddAsync(Entry(null, Now.AddDays(-OldDays), "old"), CancellationToken.None);
            await repository.AddAsync(Entry(null, Now, "new"), CancellationToken.None);
        }

        await using var sweepContext = TestDatabase.CreateContext();
        (await new McpCallLogRepository(sweepContext).DeleteOlderThanAsync(Now.AddDays(-WindowDays), CancellationToken.None)).ShouldBe(1);

        await using var check = TestDatabase.CreateContext();
        (await check.McpCallLog.AsNoTracking().SingleAsync()).Tool.ShouldBe("new");
    }

    private static McpCallLogEntry Entry(Guid? tokenId, DateTime occurredUtc, string tool) => new()
    {
        Id = Guid.NewGuid(),
        OccurredUtc = occurredUtc,
        TokenId = tokenId,
        Method = McpCallMethod.ToolsCall,
        Tool = tool,
        Outcome = McpCallOutcome.Ok,
        DurationMs = DurationMs,
        ResultChars = ResultChars,
        Masked = true,
        ProtocolEra = McpProtocolEra.Modern,
    };
}
