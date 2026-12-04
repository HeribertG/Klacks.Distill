// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Deletes the owner sessions that ended (revoked, or out of idle or absolute time) more than
/// <see cref="OwnerSessionDefaults.RetentionDays"/> days ago: once when the service starts and then every
/// <see cref="OwnerSessionDefaults.SweepIntervalHours"/> hours, on the injected clock. An ended session is refused at once whether or not
/// its row still exists; the sweep only keeps the table small. A failed sweep is logged by exception type only and the next one runs as
/// planned; no exception leaves the loop, and the service ends quietly when the application stops.
/// </summary>
/// <param name="scopes">Opens a scope per sweep for the scoped repository</param>
/// <param name="timeProvider">Drives the interval and gives the cut-off</param>
/// <param name="logger">Logs a failed sweep by exception type</param>
public sealed class OwnerSessionSweeper(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<OwnerSessionSweeper> logger) : BackgroundService
{
    private readonly PeriodicTimer _timer = new(TimeSpan.FromHours(OwnerSessionDefaults.SweepIntervalHours), timeProvider);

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
            var cutoff = timeProvider.GetUtcNow().UtcDateTime.AddDays(-OwnerSessionDefaults.RetentionDays);
            await scope.ServiceProvider.GetRequiredService<IOwnerSessionRepository>().DeleteEndedBeforeAsync(cutoff, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The sweep of the owner sessions failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
