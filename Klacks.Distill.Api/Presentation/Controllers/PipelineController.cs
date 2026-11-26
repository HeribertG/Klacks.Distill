// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Starts one pipeline pass on demand. Answers 409 with an empty body while another pass is running.
/// </summary>
/// <param name="mediator">Dispatches commands</param>
[ApiController]
[Route("api/pipeline")]
public sealed class PipelineController(IMediator mediator) : ControllerBase
{
    [HttpPost("run")]
    public async Task<ActionResult<PipelineRunResult>> Run(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RunPipelineCommand(), cancellationToken);
        if (result is not null)
        {
            return Ok(result);
        }

        Response.StatusCode = StatusCodes.Status409Conflict;
        return new EmptyResult();
    }
}
