// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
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
/// The owner's sender block rules: mail of such a sender (optionally only with a subject phrase) never becomes a note and never reaches
/// a model; the mailbox is not touched. A rule is made from a mail note (the server takes the sender from the stored reference). A
/// write body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read; a refused rule is a 400 with
/// the key of the field (nothing of the body or the sender repeated), a full list a 409, an unknown note or rule a 404. Every write
/// needs an unrestricted session: a session of the recovery way must not hide mail.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/sender-block-rules")]
public sealed class SenderBlockRulesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SenderBlockRuleSummary>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListSenderBlockRulesQuery(), cancellationToken);

    [HttpPost]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Add([FromBody] SenderBlockRuleInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new AddSenderBlockRuleCommand(input), cancellationToken);
        return result.Outcome == SenderBlockWriteOutcome.Saved
            ? StatusCode(StatusCodes.Status201Created, result.Rule)
            : Refused(result.Outcome);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Update(Guid id, [FromBody] SenderBlockRuleSubjectInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateSenderBlockRuleCommand(id, input), cancellationToken);
        return result.Outcome == SenderBlockWriteOutcome.Saved ? NoContent() : Refused(result.Outcome);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        await mediator.Send(new DeleteSenderBlockRuleCommand(id), cancellationToken) ? NoContent() : NotFound();

    private IActionResult Refused(SenderBlockWriteOutcome outcome)
    {
        switch (outcome)
        {
            case SenderBlockWriteOutcome.NotFound:
                return NotFound();
            case SenderBlockWriteOutcome.LimitReached:
                return Conflict();
            case SenderBlockWriteOutcome.NotAMailNote:
                ModelState.AddModelError(SenderBlockErrorTexts.MessageRefIdKey, SenderBlockErrorTexts.NotAMailNote);
                break;
            case SenderBlockWriteOutcome.ForgedSender:
                ModelState.AddModelError(SenderBlockErrorTexts.MessageRefIdKey, SenderBlockErrorTexts.ForgedSender);
                break;
            case SenderBlockWriteOutcome.SenderNotValid:
                ModelState.AddModelError(SenderBlockErrorTexts.MessageRefIdKey, SenderBlockErrorTexts.SenderNotValid);
                break;
            case SenderBlockWriteOutcome.DomainOfKnownService:
                ModelState.AddModelError(SenderBlockErrorTexts.WholeDomainKey, SenderBlockErrorTexts.DomainOfKnownService);
                break;
            case SenderBlockWriteOutcome.AlreadyExists:
                ModelState.AddModelError(SenderBlockErrorTexts.SubjectPhraseKey, SenderBlockErrorTexts.AlreadyExists);
                break;
            default:
                throw new UnreachableException();
        }

        return ValidationProblem(ModelState);
    }
}
