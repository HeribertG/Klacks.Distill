// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Deletes the rows of the sign-in log older than <see cref="SignInEventDefaults.RetentionDays"/> days and the brake rows that hold
/// nothing any more (not locked, no lock level, window begun more than <see cref="AuthThrottleCounters.LongestWindow"/> ago): once when
/// the service starts and then every <see cref="SignInEventDefaults.SweepIntervalHours"/> hours, on the injected clock. A brake row with a
/// lock level is never deleted, so the sweep never resets an escalation. A failed sweep is logged by exception type only and the next
/// one runs as planned; no exception leaves the loop, and the service ends quietly when the application stops.
/// </summary>
/// <param name="scopes">Opens a scope per sweep for the scoped repositories</param>
/// <param name="timeProvider">Drives the interval and gives the cut-offs</param>
/// <param name="logger">Logs a failed sweep by exception type</param>
public sealed class SignInSecuritySweeper(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<SignInSecuritySweeper> logger) : BackgroundService
{
    private readonly PeriodicTimer _timer = new(TimeSpan.FromHours(SignInEventDefaults.SweepIntervalHours), timeProvider);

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
            var now = timeProvider.GetUtcNow().UtcDateTime;
            await scope.ServiceProvider.GetRequiredService<ISignInEventRepository>()
                .DeleteOlderThanAsync(now.AddDays(-SignInEventDefaults.RetentionDays), stoppingToken);
            await scope.ServiceProvider.GetRequiredService<IAuthThrottleRepository>()
                .DeleteStaleAsync(now, now - AuthThrottleCounters.LongestWindow, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The sweep of the sign-in log and the brake failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
