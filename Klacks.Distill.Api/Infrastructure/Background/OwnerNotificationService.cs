// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Drives the owner notifications on its own, apart from the pipeline: one tick when the service starts and then one every
/// <see cref="OwnerNotificationRules.TickSeconds"/> seconds on the injected clock (so a security alert leaves within about a minute).
/// Each tick opens a new scope and runs six steps, detect, reconcile, the reminders of the recovery way (rows of the sign-in log), the
/// detection of security alerts in the sign-in log, their dispatch and the scheduled dispatch, each in its own try (a failing security dispatch never skips the scheduled one), so a failing step is logged by step name and exception type only and neither
/// the next step nor the next tick is stopped; a failed detect skips the reconcile (a failed read must not look like "all clear").
/// The three security steps run even when the detect step failed (they read the sign-in log only) and share a time budget of their own,
/// so a slow detect never starves them. Detect and reconcile share one time budget of <see cref="OwnerNotificationRules.TickTimeLimitSeconds"/> seconds; the dispatch step
/// has a budget of its own of the same length (a slow detect never takes time from it), and each budget is linked to the stop of the
/// application only, so a hanging call cannot hold the loop and a stop reaches every step.
/// The whole tick, scope creation and scope disposal included, runs in one more try: a failure there is logged by exception type only.
/// No exception leaves the loop (it would stop the host) except the cancellation of a stop, which ends the service quietly.
/// </summary>
/// <param name="scopes">Opens a scope per tick for the scoped detector, ledger and dispatcher</param>
/// <param name="timeProvider">Drives the tick interval and the tick time limit</param>
/// <param name="logger">Logs a failed step by step name and exception type</param>
public sealed class OwnerNotificationService(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<OwnerNotificationService> logger) : BackgroundService
{
    private const string DetectStep = "Detect";
    private const string ReconcileStep = "Reconcile";
    private const string ReminderStep = "RecoveryReminders";
    private const string SecurityStep = "SecurityDetect";
    private const string SecurityDispatchStep = "SecurityDispatch";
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
                await GuardedTickAsync(stoppingToken);
            }
            while (await _timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task GuardedTickAsync(CancellationToken stoppingToken)
    {
        try
        {
            await TickAsync(stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning("Owner notification tick failed ({ExceptionType})", exception.GetType().Name);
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

        using (var securityLimit = new CancellationTokenSource(TickTimeLimit, timeProvider))
        using (var securityLinked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, securityLimit.Token))
        {
            await StepAsync(
                ReminderStep, () => services.GetRequiredService<RecoveryReminderWriter>().WriteDueAsync(securityLinked.Token), stoppingToken);
            await StepAsync(
                SecurityStep, () => services.GetRequiredService<SecurityAlertDetector>().DetectAsync(securityLinked.Token), stoppingToken);
            await StepAsync(
                SecurityDispatchStep,
                async () =>
                {
                    await services.GetRequiredService<OwnerNotificationDispatcher>().DispatchSecurityAsync(securityLinked.Token);
                    return true;
                },
                stoppingToken);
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
