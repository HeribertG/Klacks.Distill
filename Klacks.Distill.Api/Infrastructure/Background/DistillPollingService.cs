// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Runs the pipeline at the configured interval, each pass in its own scope. No exception leaves a
/// pass, because an exception escaping a background service stops the host. The result line of a pass names its counters (with those of the retention purge
/// that ran after it) and the cause of a closed model gate (<c>open</c> when there is none).
/// </summary>
/// <param name="scopeFactory">Creates the scope of one pass</param>
/// <param name="options">Poll interval and the on/off switch</param>
/// <param name="gate">Allows one pass at a time; a tick is skipped while a pass runs</param>
/// <param name="failureRecorder">Records a pass that failed before the pipeline could begin</param>
/// <param name="logger">Logs pass results and failures</param>
public sealed class DistillPollingService(
    IServiceScopeFactory scopeFactory,
    IOptions<DistillOptions> options,
    IPipelineRunGate gate,
    IPipelineStartFailureRecorder failureRecorder,
    ILogger<DistillPollingService> logger) : BackgroundService
{
    private const string ModelGateOpen = "open";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.PollingEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(DistillOptions.MinPollIntervalMinutes, options.Value.PollIntervalMinutes)));
        do
        {
            await RunPassAsync(stoppingToken);
        }
        while (await WaitAsync(timer, stoppingToken));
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

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
