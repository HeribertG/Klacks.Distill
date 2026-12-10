// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The name list of the speech input: the built-in names and the owner's entries (term and mishearings). A write body over
/// <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read; a refused entry is a 400 with the key of the
/// field (nothing of the body repeated), a full list a 409, an unknown id a 404. Changing or removing an entry needs an unrestricted
/// session (a session of the recovery way may only add). The list stays on this server; only the AI correction sends its terms to the default model.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/speech/glossary")]
public sealed class SpeechGlossaryController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<SpeechGlossarySummary> Get(CancellationToken cancellationToken) =>
        mediator.Send(new GetSpeechGlossaryQuery(), cancellationToken);

    [HttpPost]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Add([FromBody] SpeechGlossaryEntryInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new AddSpeechGlossaryEntryCommand(input), cancellationToken);
        return result.Outcome == SpeechGlossaryWriteOutcome.Saved
            ? StatusCode(StatusCodes.Status201Created, result.Entry)
            : Refused(result.Outcome);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Update(Guid id, [FromBody] SpeechGlossaryEntryInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateSpeechGlossaryEntryCommand(id, input), cancellationToken);
        return result.Outcome == SpeechGlossaryWriteOutcome.Saved ? NoContent() : Refused(result.Outcome);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        await mediator.Send(new DeleteSpeechGlossaryEntryCommand(id), cancellationToken) ? NoContent() : NotFound();

    private IActionResult Refused(SpeechGlossaryWriteOutcome outcome)
    {
        switch (outcome)
        {
            case SpeechGlossaryWriteOutcome.NotFound:
                return NotFound();
            case SpeechGlossaryWriteOutcome.LimitReached:
                return Conflict();
            case SpeechGlossaryWriteOutcome.TermTaken:
                ModelState.AddModelError(SpeechGlossaryErrorTexts.TermKey, SpeechGlossaryErrorTexts.TermTaken);
                break;
            case SpeechGlossaryWriteOutcome.MishearingNotValid:
                ModelState.AddModelError(SpeechGlossaryErrorTexts.MishearingsKey, SpeechGlossaryErrorTexts.MishearingNotValid);
                break;
            default:
                ModelState.AddModelError(SpeechGlossaryErrorTexts.TermKey, SpeechGlossaryErrorTexts.TermNotValid);
                break;
        }

        return ValidationProblem(ModelState);
    }
}
