// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Deletes the rows of the MCP call log older than <see cref="McpDefaults.CallLogRetentionDays"/> days: once when the service starts and
/// then every <see cref="McpDefaults.CallLogSweepIntervalHours"/> hours, on the injected clock. A failed sweep is logged by exception type
/// only and the next one runs as planned; no exception leaves the loop (it would stop the host), and the service ends quietly when the
/// application stops.
/// </summary>
/// <param name="scopes">Opens a scope per sweep for the scoped repository</param>
/// <param name="timeProvider">Drives the interval and gives the cut-off</param>
/// <param name="logger">Logs a failed sweep by exception type</param>
public sealed class McpCallLogSweeper(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<McpCallLogSweeper> logger) : BackgroundService
{
    private readonly PeriodicTimer _timer = new(TimeSpan.FromHours(McpDefaults.CallLogSweepIntervalHours), timeProvider);

    public override void Dispose()
    {
        _timer.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            do
            {
                await SweepAsync(stoppingToken);
            }
            while (await _timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task SweepAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var cutoff = timeProvider.GetUtcNow().UtcDateTime.AddDays(-McpDefaults.CallLogRetentionDays);
            await scope.ServiceProvider.GetRequiredService<IMcpCallLogRepository>().DeleteOlderThanAsync(cutoff, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The sweep of the MCP call log failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
