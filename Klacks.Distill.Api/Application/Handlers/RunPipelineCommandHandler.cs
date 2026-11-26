// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Runs one pipeline pass on demand, unless another pass is already running; then it returns null.
/// </summary>
/// <param name="pipeline">The read-and-distill pipeline</param>
/// <param name="gate">Allows one pass at a time</param>
public sealed class RunPipelineCommandHandler(IDistillPipeline pipeline, IPipelineRunGate gate)
    : IRequestHandler<RunPipelineCommand, PipelineRunResult?>
{
    public async Task<PipelineRunResult?> Handle(RunPipelineCommand request, CancellationToken cancellationToken)
    {
        using var lease = gate.TryEnter();
        return lease is null ? null : await pipeline.RunOnceAsync(cancellationToken);
    }
}
