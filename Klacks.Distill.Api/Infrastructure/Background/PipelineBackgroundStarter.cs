// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Runs one pass in its own scope on a pool thread, holding the run gate for the whole pass. No exception leaves the background
/// task; a failure is logged with its type name only (the status store shows it as failed, also a failure to create the pipeline,
/// which the recorder writes because the pipeline's own status recording never began). At shutdown the application's stopping
/// token cancels the pass and the host waits for it to end, so the status says cancelled and the scope is not disposed under it.
/// </summary>
/// <param name="scopeFactory">Creates the scope of the pass</param>
/// <param name="gate">One pass at a time, shared with the timer and the run request</param>
/// <param name="failureRecorder">Records a pass that failed before the pipeline could begin</param>
/// <param name="lifetime">Its stopping token cancels the pass at shutdown</param>
/// <param name="logger">Logs the end of the pass</param>
public sealed class PipelineBackgroundStarter(
    IServiceScopeFactory scopeFactory,
    IPipelineRunGate gate,
    IPipelineStartFailureRecorder failureRecorder,
    IHostApplicationLifetime lifetime,
    ILogger<PipelineBackgroundStarter> logger) : IPipelineBackgroundStarter, IHostedService
{
    private readonly Lock _startLock = new();
    private Task _current = Task.CompletedTask;

    public bool TryStart()
    {
        lock (_startLock)
        {
            var lease = gate.TryEnter();
            if (lease is null)
            {
                return false;
            }

            _current = Task.Run(() => RunAsync(lease));
            return true;
        }
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task pending;
        lock (_startLock)
        {
            pending = _current;
        }

        try
        {
            await pending.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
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

    private async Task RunAsync(IDisposable lease)
    {
        using (lease)
        {
            var stopping = lifetime.ApplicationStopping;
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var pipeline = ResolvePipeline(scope.ServiceProvider);
                var result = await pipeline.RunOnceAsync(stopping);
                logger.LogInformation(
                    "Background pipeline pass: fetched {Fetched}, distilled {Distilled}, bulk {Bulk}, failed {Failed}",
                    result.Fetched, result.Distilled, result.Bulk, result.Failed);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                logger.LogError("Background pipeline pass failed ({ExceptionType})", exception.GetType().Name);
            }
        }
    }
}
