// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Ends expired links and forgets finished ones every <see cref="LinkedDeviceDefaults.LinkSweepIntervalSeconds"/> seconds, so an
/// abandoned link does not keep its helper running; when Distill stops, every pending link is ended and its helper with it. No
/// exception leaves a sweep.
/// </summary>
/// <param name="linking">The link flow</param>
/// <param name="timeProvider">Drives the interval</param>
/// <param name="logger">Logs a failed sweep by exception type</param>
public sealed class LinkedDeviceLinkSweeper(LinkedDeviceLinking linking, TimeProvider timeProvider, ILogger<LinkedDeviceLinkSweeper> logger)
    : BackgroundService
{
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await linking.EndAllAsync();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(LinkedDeviceDefaults.LinkSweepIntervalSeconds), timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await linking.SweepAsync();
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning("The sweep of pending links failed ({ExceptionType})", exception.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
