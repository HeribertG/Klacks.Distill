// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.OwnerNotifications;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Drives the owner notifications on its own, apart from the pipeline: one tick when the service starts and then one every
/// <see cref="OwnerNotificationRules.TickSeconds"/> seconds on the injected clock. Each tick opens a new scope and runs three steps,
/// detect, reconcile and dispatch, each in its own try, so a failing step is logged by step name and exception type only and neither
/// the next step nor the next tick is stopped; a failed detect skips the reconcile (a failed read must not look like "all clear").
/// Detect and reconcile share one time budget of <see cref="OwnerNotificationRules.TickTimeLimitSeconds"/> seconds; the dispatch step
/// has a budget of its own of the same length (a slow detect never takes time from it), and each budget is linked to the stop of the
/// application only, so a hanging call cannot hold the loop and a stop reaches every step.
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
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;

        using (var timeLimit = new CancellationTokenSource(TickTimeLimit, timeProvider))
        using (var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeLimit.Token))
        {
            var token = linked.Token;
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
        }

        if (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        using var dispatchLimit = new CancellationTokenSource(TickTimeLimit, timeProvider);
        using var dispatchLinked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, dispatchLimit.Token);
        await StepAsync(
            DispatchStep,
            async () =>
            {
                await services.GetRequiredService<OwnerNotificationDispatcher>().DispatchAsync(dispatchLinked.Token);
                return true;
            },
            stoppingToken);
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
