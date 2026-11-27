// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Runs one pipeline pass on demand, unless another pass is already running; then it returns null. The pipeline is created only after
/// the run gate was taken, so a failure to create it (a wrong time zone) is recorded as a failed pass without hiding a pass that runs,
/// and the failure then reaches the caller unchanged.
/// </summary>
/// <param name="createPipeline">Creates the read-and-distill pipeline from the request's scope</param>
/// <param name="gate">Allows one pass at a time</param>
/// <param name="failureRecorder">Records a pass that failed before the pipeline could begin</param>
public sealed class RunPipelineCommandHandler(
    Func<IDistillPipeline> createPipeline, IPipelineRunGate gate, IPipelineStartFailureRecorder failureRecorder)
    : IRequestHandler<RunPipelineCommand, PipelineRunResult?>
{
    public async Task<PipelineRunResult?> Handle(RunPipelineCommand request, CancellationToken cancellationToken)
    {
        using var lease = gate.TryEnter();
        if (lease is null)
        {
            return null;
        }

        IDistillPipeline pipeline;
        try
        {
            pipeline = createPipeline();
        }
        catch (Exception)
        {
            failureRecorder.RecordFailure();
            throw;
        }

        return await pipeline.RunOnceAsync(cancellationToken);
    }
}
