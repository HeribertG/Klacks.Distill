// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Deletes the assistant messages whose retention time is over: once when the service starts and then every
/// <see cref="AssistantDefaults.HistorySweepIntervalHours"/> hours, on the injected clock. A failed sweep is logged by exception type
/// only and the next one runs as planned; no exception leaves the loop (it would stop the host), and the service ends quietly when
/// the application stops.
/// </summary>
/// <param name="scopes">Opens a scope per sweep for the scoped repository</param>
/// <param name="timeProvider">Drives the interval</param>
/// <param name="logger">Logs a failed sweep by exception type</param>
public sealed class AssistantHistorySweeper(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<AssistantHistorySweeper> logger) : BackgroundService
{
    private readonly PeriodicTimer _timer = new(TimeSpan.FromHours(AssistantDefaults.HistorySweepIntervalHours), timeProvider);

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
            await scope.ServiceProvider.GetRequiredService<IAssistantHistoryRepository>().DeleteExpiredAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The sweep of the assistant history failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
