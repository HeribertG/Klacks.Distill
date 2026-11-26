// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Runs one pipeline pass on demand.
/// </summary>
/// <param name="pipeline">The read-and-distill pipeline</param>
public sealed class RunPipelineCommandHandler(IDistillPipeline pipeline) : IRequestHandler<RunPipelineCommand, PipelineRunResult>
{
    public Task<PipelineRunResult> Handle(RunPipelineCommand request, CancellationToken cancellationToken) =>
        pipeline.RunOnceAsync(cancellationToken);
}
