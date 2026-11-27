// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts a pass in the background unless one is already running.
/// </summary>
/// <param name="starter">Takes the run gate and runs the pass outside the request</param>
public sealed class StartPipelinePassCommandHandler(IPipelineBackgroundStarter starter)
    : IRequestHandler<StartPipelinePassCommand, StartPipelinePassResult>
{
    public Task<StartPipelinePassResult> Handle(StartPipelinePassCommand request, CancellationToken cancellationToken) =>
        Task.FromResult(starter.TryStart() ? StartPipelinePassResult.Started : StartPipelinePassResult.AlreadyRunning);
}
