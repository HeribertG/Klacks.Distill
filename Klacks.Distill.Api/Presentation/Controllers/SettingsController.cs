// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Note language and daily token budget, and the schedule of the automatic reading, as the owner changes them in the web UI; the
/// stored values win over the configuration (language and budget from the next pass on, the schedule at the next check of the timer).
/// A session restricted to the recovery way may change the language and keep or lower the budget, never raise it (403 with the
/// restricted mark, like a route of the unrestricted policy). The web UI reports its UI language with PUT …/note-language/ui-language:
/// the note language follows it until the owner chose a note language himself (204; 400 for a value that is not a short language code).
/// The briefing settings (GET/PUT …/briefing) hold the switch of the briefing sentence and the pause after which the briefing is offered.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/settings")]
public sealed class SettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<DistillSettingsSummary> Get(CancellationToken cancellationToken) =>
        mediator.Send(new GetDistillSettingsQuery(), cancellationToken);

    /// <response code="204">Stored.</response>
    /// <response code="403">A session restricted to the recovery way asked for a higher daily token budget; header
    /// <c>X-Distill-Restricted: recovery</c>, nothing was stored.</response>
    [HttpPut]
    public async Task<IActionResult> Update([FromBody] DistillSettingsInput input, CancellationToken cancellationToken)
    {
        var restricted = OwnerSessionFeature.Of(HttpContext) is not { RecoveryRestricted: false };
        if (await mediator.Send(new UpdateDistillSettingsCommand(input, restricted), cancellationToken) == UpdateDistillSettingsResult.Saved)
        {
            return NoContent();
        }

        Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] = UnrestrictedSessionRequirement.ResponseHeaderValue;
        return StatusCode(StatusCodes.Status403Forbidden);
    }

    /// <response code="204">Reported; the note language follows unless the owner chose it himself.</response>
    [HttpPut("note-language/ui-language")]
    public async Task<IActionResult> FollowUiLanguage([FromBody] UiLanguageInput input, CancellationToken cancellationToken)
    {
        await mediator.Send(new FollowUiLanguageCommand(input.Language), cancellationToken);
        return NoContent();
    }

    [HttpGet("briefing")]
    public Task<BriefingSettingsSummary> GetBriefing(CancellationToken cancellationToken) =>
        mediator.Send(new GetBriefingSettingsQuery(), cancellationToken);

    /// <response code="204">Stored; the sentence follows from the next distilled note on, the pause at the next briefing read.</response>
    [HttpPut("briefing")]
    public async Task<IActionResult> UpdateBriefing([FromBody] BriefingSettingsInput input, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdateBriefingSettingsCommand(input), cancellationToken);
        return NoContent();
    }

    [HttpGet("polling")]
    public Task<PollingSettingsSummary> GetPolling(CancellationToken cancellationToken) =>
        mediator.Send(new GetPollingSettingsQuery(), cancellationToken);

    [HttpPut("polling")]
    public async Task<IActionResult> UpdatePolling([FromBody] PollingSettingsInput input, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdatePollingSettingsCommand(input), cancellationToken);
        return NoContent();
    }
}
