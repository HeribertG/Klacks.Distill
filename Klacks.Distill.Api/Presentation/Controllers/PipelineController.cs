// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Shows the pipeline status and starts one pipeline pass on demand, in the background (start, 202) or within the request (run, for
/// the scripts). Both answer 409 while another pass is running.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/pipeline")]
public sealed class PipelineController(IMediator mediator) : ControllerBase
{
    [HttpGet("status")]
    public Task<PipelineStatus> Status(CancellationToken cancellationToken) =>
        mediator.Send(new GetPipelineStatusQuery(), cancellationToken);

    [HttpPost("start")]
    public async Task<IActionResult> Start(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new StartPipelinePassCommand(), cancellationToken);
        return result == StartPipelinePassResult.Started ? StatusCode(StatusCodes.Status202Accepted) : Conflict();
    }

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
