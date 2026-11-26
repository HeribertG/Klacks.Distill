// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Starts one pipeline pass on demand.
/// </summary>
/// <param name="mediator">Dispatches commands</param>
[ApiController]
[Route("api/pipeline")]
public sealed class PipelineController(IMediator mediator) : ControllerBase
{
    [HttpPost("run")]
    public Task<PipelineRunResult> Run(CancellationToken cancellationToken) =>
        mediator.Send(new RunPipelineCommand(), cancellationToken);
}
