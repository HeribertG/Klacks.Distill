// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Runs the pipeline at the interval the owner set, each pass in its own scope. Every <see cref="RecheckSeconds"/> seconds it reads the
/// schedule again (the owner's switch and interval, else the configuration), so a change in the settings applies without a restart.
/// A pass is due when the last pass of any kind (this timer's or a manual one) ended at least one interval ago, or when none has ended
/// since the process started; with the owner's switch off no pass starts, also not at the start. The configuration key
/// <c>Distill:PollingEnabled</c> = false is an operator kill switch: the service then does nothing at all. No exception leaves a
/// pass or a schedule read, because an exception escaping a background service stops the host; an unreadable schedule is logged as a
/// warning at most once every <see cref="ScheduleReadWarningMinutes"/> minutes. The result line of a pass names its
/// counters (with those of the retention purge that ran after it) and the cause of a closed model gate (<c>open</c> when there is none).
/// </summary>
/// <param name="scopeFactory">Creates the scope of one pass and of one schedule read</param>
/// <param name="options">The operator kill switch</param>
/// <param name="gate">Allows one pass at a time; a due pass is skipped while another runs</param>
/// <param name="failureRecorder">Records a pass that failed before the pipeline could begin</param>
/// <param name="statusStore">Tells when the last pass ended, whoever started it</param>
/// <param name="timeProvider">Names now and waits between two checks</param>
/// <param name="logger">Logs pass results and failures</param>
public sealed class DistillPollingService(
    IServiceScopeFactory scopeFactory,
    IOptions<DistillOptions> options,
    IPipelineRunGate gate,
    IPipelineStartFailureRecorder failureRecorder,
    IPipelineStatusStore statusStore,
    TimeProvider timeProvider,
    ILogger<DistillPollingService> logger) : BackgroundService
{
    public const int RecheckSeconds = 30;
    public const int ScheduleReadWarningMinutes = 5;

    private const string ModelGateOpen = "open";

    private DateTime? _lastScheduleWarningUtc;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.PollingEnabled)
        {
            return;
        }

        DateTime? lastAttemptUtc = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var schedule = await ReadScheduleAsync(stoppingToken);
            if (schedule is { Enabled: true } && IsDue(schedule, lastAttemptUtc))
            {
                lastAttemptUtc = timeProvider.GetUtcNow().UtcDateTime;
                await RunPassAsync(stoppingToken);
            }

            if (!await WaitAsync(stoppingToken))
            {
                return;
            }
        }
    }

    internal async Task RunPassAsync(CancellationToken stoppingToken)
    {
        using var lease = gate.TryEnter();
        if (lease is null)
        {
            logger.LogInformation("Pipeline pass skipped: another pass is still running");
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var pipeline = ResolvePipeline(scope.ServiceProvider);
            var result = await pipeline.RunOnceAsync(stoppingToken);
            logger.LogInformation(
                "Pipeline pass: fetched {Fetched}, distilled {Distilled}, bulk {Bulk}, failed {Failed}, deferred {Deferred}, over budget {SkippedForBudget}, no LLM {SkippedNoLlm}, LLM unavailable {LlmUnavailable}, bulk promoted {BulkPromoted}, bulk unchecked {BulkUnchecked}, bulk rechecked {BulkRechecked}, bulk recheck promoted {BulkRecheckPromoted}, bulk recheck given up {BulkRecheckGivenUp}, bulk recheck gone {BulkRecheckGone}, model gate {ModelGateCause}, notes purged {NotesPurged}, references removed {ReferencesRemoved}, references bared {ReferencesBared}, service warnings {ServiceWarnings}, service unverified {ServiceUnverified}",
                result.Fetched, result.Distilled, result.Bulk, result.Failed, result.Deferred, result.SkippedForBudget, result.SkippedNoLlm, result.LlmUnavailable,
                result.BulkPromoted, result.BulkUnchecked, result.BulkRechecked, result.BulkRecheckPromoted, result.BulkRecheckGivenUp, result.BulkRecheckGone,
                result.ModelGateCause ?? ModelGateOpen, result.NotesPurged, result.ReferencesRemoved, result.ReferencesBared,
                result.ServiceWarnings, result.ServiceUnverified);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError("Pipeline pass failed ({ExceptionType})", exception.GetType().Name);
        }
    }

    private IDistillPipeline ResolvePipeline(IServiceProvider services)
    {
        try
        {
            return services.GetRequiredService<IDistillPipeline>();
        }
        catch (Exception)
        {
            failureRecorder.RecordFailure();
            throw;
        }
    }

    private bool IsDue(EffectivePollingSchedule schedule, DateTime? lastAttemptUtc)
    {
        var lastEndUtc = statusStore.Snapshot().LastPass?.FinishedUtc;
        var reference = lastAttemptUtc is { } attempt && lastEndUtc is { } end ? (attempt > end ? attempt : end) : lastAttemptUtc ?? lastEndUtc;
        return reference is null || timeProvider.GetUtcNow().UtcDateTime - reference.Value >= TimeSpan.FromMinutes(schedule.PollIntervalMinutes);
    }

    private async Task<EffectivePollingSchedule?> ReadScheduleAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IPollingScheduleProvider>().GetAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            WarnScheduleUnreadable(exception);
            return null;
        }
    }

    private void WarnScheduleUnreadable(Exception exception)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (_lastScheduleWarningUtc is { } last && now - last < TimeSpan.FromMinutes(ScheduleReadWarningMinutes))
        {
            return;
        }

        _lastScheduleWarningUtc = now;
        logger.LogWarning("Polling schedule could not be read ({ExceptionType}); no pass is started at this check", exception.GetType().Name);
    }

    private async Task<bool> WaitAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(RecheckSeconds), timeProvider, stoppingToken);
            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
