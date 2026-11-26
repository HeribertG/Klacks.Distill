// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Note language and daily token budget, as the owner changes them in the web UI; the stored values win over the configuration
/// from the next pass on.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/settings")]
public sealed class SettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<DistillSettingsSummary> Get(CancellationToken cancellationToken) =>
        mediator.Send(new GetDistillSettingsQuery(), cancellationToken);

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] DistillSettingsInput input, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdateDistillSettingsCommand(input), cancellationToken);
        return NoContent();
    }
}
