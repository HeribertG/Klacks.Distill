// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Installs the models of the local speech service by itself, so speech works after a fresh installation without anyone doing
/// anything: a pass of <see cref="SpeechModelInstaller"/> runs when the service starts and again until both models are there.
/// After a failed pass (no internet, the speech service not up yet) the next one waits
/// <see cref="SpeechModelInstallRules.RetryDelay"/>; with speech switched off it looks again after
/// <see cref="SpeechModelInstallRules.RecheckWhileOffSeconds"/> seconds. Once the models are ready it ends. A pass that throws is logged
/// by exception type only and counts as failed; no exception leaves the loop (it would stop the host), and the service ends quietly
/// when the application stops.
/// </summary>
/// <param name="scopes">Opens a scope per pass for the scoped installer</param>
/// <param name="status">Receives the failed state of a pass that threw</param>
/// <param name="timeProvider">Drives the waits between passes</param>
/// <param name="logger">Logs a pass that threw, by exception type</param>
public sealed class SpeechModelInstallService(
    IServiceScopeFactory scopes,
    SpeechModelInstallStatus status,
    TimeProvider timeProvider,
    ILogger<SpeechModelInstallService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var failures = 0;
            while (true)
            {
                var state = await RunPassAsync(stoppingToken);
                if (state == SpeechModelInstallState.Ready)
                {
                    return;
                }

                failures = state == SpeechModelInstallState.FailedWillRetry ? failures + 1 : 0;
                var wait = failures > 0
                    ? SpeechModelInstallRules.RetryDelay(failures)
                    : TimeSpan.FromSeconds(SpeechModelInstallRules.RecheckWhileOffSeconds);
                await Task.Delay(wait, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task<SpeechModelInstallState> RunPassAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SpeechModelInstaller>().RunOnceAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("A pass of the speech model installation failed ({ExceptionType})", exception.GetType().Name);
            status.Set(SpeechModelInstallState.FailedWillRetry);
            return SpeechModelInstallState.FailedWillRetry;
        }
    }
}
