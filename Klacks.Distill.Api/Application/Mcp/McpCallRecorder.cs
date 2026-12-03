// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// Runs one MCP call and writes one row of the call log when it ends, however it ends: the moment, the token, the method, the tool name
/// from the catalogue (or unknown), the outcome code, the duration, the length of the result, whether it was masked and the protocol era.
/// The row holds no argument, no result, no client text and no address. The write does not depend on the caller's cancellation, so a
/// call that timed out is logged too, and a failing write is logged by the type of its exception and never fails the call.
/// </summary>
/// <param name="repository">Stores the rows</param>
/// <param name="timeProvider">Gives the moment and the duration</param>
/// <param name="logger">Receives the type of an exception of a failed write</param>
public sealed class McpCallRecorder(IMcpCallLogRepository repository, TimeProvider timeProvider, ILogger<McpCallRecorder> logger)
{
    /// <param name="context">The token and the era of the call</param>
    /// <param name="method">The request method of the call</param>
    /// <param name="body">Runs the call; it tells the report how it ended</param>
    public async Task<TResult> RecordAsync<TResult>(McpCallContext context, McpCallMethod method, Func<McpCallReport, Task<TResult>> body)
    {
        var report = new McpCallReport();
        var started = timeProvider.GetTimestamp();
        try
        {
            return await body(report);
        }
        finally
        {
            await WriteAsync(context, method, report, timeProvider.GetElapsedTime(started));
        }
    }

    /// <param name="context">The token and the era of the call</param>
    /// <param name="method">The request method of the call</param>
    /// <param name="body">Runs the call; it tells the report how it ended</param>
    public Task RecordAsync(McpCallContext context, McpCallMethod method, Func<McpCallReport, Task> body) =>
        RecordAsync(context, method, async report =>
        {
            await body(report);
            return true;
        });

    private async Task WriteAsync(McpCallContext context, McpCallMethod method, McpCallReport report, TimeSpan duration)
    {
        try
        {
            await repository.AddAsync(
                new McpCallLogEntry
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = timeProvider.GetUtcNow().UtcDateTime,
                    TokenId = context.TokenId,
                    Method = method,
                    Tool = report.Tool,
                    Outcome = report.Outcome,
                    DurationMs = (int)Math.Min(duration.TotalMilliseconds, int.MaxValue),
                    ResultChars = report.ResultChars,
                    Masked = context.IsMasked,
                    ProtocolEra = context.Era,
                },
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning("An MCP call could not be written to the call log ({ExceptionType})", exception.GetType().Name);
        }
    }
}
