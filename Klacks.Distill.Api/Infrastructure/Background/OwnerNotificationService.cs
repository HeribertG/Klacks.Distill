// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.OwnerNotifications;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Drives the owner notifications on its own, apart from the pipeline: one tick when the service starts and then one every
/// <see cref="OwnerNotificationRules.TickSeconds"/> seconds on the injected clock. Each tick opens a new scope and runs three steps,
/// detect, reconcile and dispatch, each in its own try, so a failing step is logged by step name and exception type only and neither
/// the next step nor the next tick is stopped; a failed detect skips the reconcile (a failed read must not look like "all clear").
/// A tick is cut after <see cref="OwnerNotificationRules.TickTimeLimitSeconds"/> seconds, so a hanging call cannot hold the loop.
/// No exception leaves the loop (it would stop the host), and the service ends quietly when the application stops.
/// </summary>
/// <param name="scopes">Opens a scope per tick for the scoped detector, ledger and dispatcher</param>
/// <param name="timeProvider">Drives the tick interval and the tick time limit</param>
/// <param name="logger">Logs a failed step by step name and exception type</param>
public sealed class OwnerNotificationService(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<OwnerNotificationService> logger) : BackgroundService
{
    private const string DetectStep = "Detect";
    private const string ReconcileStep = "Reconcile";
    private const string DispatchStep = "Dispatch";

    private static readonly TimeSpan TickTimeLimit = TimeSpan.FromSeconds(OwnerNotificationRules.TickTimeLimitSeconds);

    private readonly PeriodicTimer _timer = new(TimeSpan.FromSeconds(OwnerNotificationRules.TickSeconds), timeProvider);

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
                await TickAsync(stoppingToken);
            }
            while (await _timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task TickAsync(CancellationToken stoppingToken)
    {
        using var timeLimit = new CancellationTokenSource(TickTimeLimit, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeLimit.Token);
        var token = linked.Token;
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;

        var conditions = await StepAsync(
            DetectStep, () => services.GetRequiredService<OwnerNotificationDetector>().DetectAsync(token), stoppingToken);
        if (conditions is not null && !token.IsCancellationRequested)
        {
            await StepAsync(
                ReconcileStep,
                async () =>
                {
                    await services.GetRequiredService<OwnerNotificationLedger>()
                        .ReconcileAsync(conditions, timeProvider.GetUtcNow().UtcDateTime, token);
                    return true;
                },
                stoppingToken);
        }

        if (!token.IsCancellationRequested)
        {
            await StepAsync(
                DispatchStep,
                async () =>
                {
                    await services.GetRequiredService<OwnerNotificationDispatcher>().DispatchAsync(token);
                    return true;
                },
                stoppingToken);
        }
    }

    private async Task<T?> StepAsync<T>(string step, Func<Task<T>> run, CancellationToken stoppingToken)
    {
        try
        {
            return await run();
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("Owner notification step {Step} failed ({ExceptionType})", step, exception.GetType().Name);
            return default;
        }
    }
}
