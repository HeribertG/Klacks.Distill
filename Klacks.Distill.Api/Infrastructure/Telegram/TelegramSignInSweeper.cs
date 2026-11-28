// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Sweeps abandoned Telegram sign-ins every <see cref="TelegramSignInRules.ExpirySweepIntervalSeconds"/> seconds, so an expired
/// sign-in does not keep its socket and api_hash in memory until the next start or the shutdown. Each sweep disposes the expired
/// connections under their gates and skips a sign-in whose step is running (the step ends it). The timer is created with the
/// service, on <paramref name="timeProvider"/>. No exception leaves a sweep (it would stop the host); the service ends quietly when
/// the application stops.
/// </summary>
/// <param name="store">Holds the waiting sign-ins</param>
/// <param name="timeProvider">Drives the interval and gives "now"</param>
/// <param name="logger">Logs a failed sweep by exception type</param>
public sealed class TelegramSignInSweeper(
    IPendingTelegramSignInStore store, TimeProvider timeProvider, ILogger<TelegramSignInSweeper> logger) : BackgroundService
{
    private readonly PeriodicTimer _timer = new(TimeSpan.FromSeconds(TelegramSignInRules.ExpirySweepIntervalSeconds), timeProvider);

    public override void Dispose()
    {
        _timer.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await _timer.WaitForNextTickAsync(stoppingToken))
            {
                await SweepAsync();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task SweepAsync()
    {
        try
        {
            await store.SweepExpiredAsync(timeProvider.GetUtcNow().UtcDateTime);
        }
        catch (Exception exception)
        {
            logger.LogWarning("The sweep of expired Telegram sign-ins failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
