// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The briefing ("Seit deinem letzten Besuch"): GET reads the new open notes since the owner's last look as at most seven points (the
/// stored briefing sentence of each note, or its topic) and says whether the UI should offer it on its own; no model is called.
/// POST …/seen moves the mark of the last look forward to the end of the shown window (204). Notes excluded from AI, of a notify-only
/// account, expired or no longer open never appear.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/briefing")]
public sealed class BriefingController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<BriefingAnswer> Get(CancellationToken cancellationToken) => mediator.Send(new GetBriefingQuery(), cancellationToken);

    /// <response code="204">The mark of the last look moved forward (or stayed, when it was already later).</response>
    [HttpPost("seen")]
    public async Task<IActionResult> Seen([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] BriefingSeenInput? input, CancellationToken cancellationToken)
    {
        await mediator.Send(new MarkBriefingSeenCommand(input?.UntilUtc), cancellationToken);
        return NoContent();
    }
}
