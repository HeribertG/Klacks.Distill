// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Linking WhatsApp and Signal accounts (design 8.3; the answers of the table in plan 1i1 Task C4a). Every route needs the owner
/// session and the request guard header; a body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is
/// read (the phone number is a secret: never logged, never returned). A start answers 200 with the link id, 400, 409
/// <c>{kind: HelperMissing|HelperRejected, reason}</c> or 429 <c>{kind: LinkPending}</c>; a re-link also 404, 400
/// <c>{kind: NotLinkedDeviceAccount}</c> and 409 <c>{kind: StillLinked}</c>. The link state is read with GET (200 or 404); only its
/// Step answer carries the link data. Cancel answers 204 or 404.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/linked-device-links")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class LinkedDeviceLinksController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    private const string HelperMissingKind = "HelperMissing";
    private const string HelperRejectedKind = "HelperRejected";
    private const string LinkPendingKind = "LinkPending";
    private const string NotLinkedDeviceAccountKind = "NotLinkedDeviceAccount";
    private const string StillLinkedKind = "StillLinked";

    /// <response code="200">A fresh helper is linking. Body: <c>linkId</c>, <c>expiresUtc</c>.</response>
    /// <response code="400">Malformed body, a phone with QR or without code, a pairing code for Signal, WhatsApp without
    /// <c>notBusinessConfirmed: true</c>, a display name that cleans to nothing, or an unknown icon key; nothing was started.</response>
    /// <response code="409">Body <c>{ kind: HelperMissing | HelperRejected, reason }</c>: the helper is not installed or not verified.</response>
    /// <response code="429">Body <c>{ kind: LinkPending }</c>: another link is running.</response>
    [HttpPost]
    public async Task<IActionResult> Start([FromBody] StartLinkInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new StartLinkCommand(input), cancellationToken);
        recorder.LinkStarted(outcome.Result, outcome.LinkId);
        return Answer(outcome);
    }

    /// <response code="200">As for a start.</response>
    /// <response code="400">Malformed body, or body <c>{ kind: NotLinkedDeviceAccount }</c>.</response>
    /// <response code="404">No account has this id, or the account is being deleted.</response>
    /// <response code="409">Body <c>{ kind: StillLinked }</c> (the account needs no new link), or the helper is not available as for a
    /// start.</response>
    /// <response code="429">As for a start.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("accounts/{accountId:guid}")]
    public async Task<IActionResult> Relink(Guid accountId, [FromBody] RelinkInput input, CancellationToken cancellationToken) =>
        Answer(await mediator.Send(new StartRelinkCommand(accountId, input), cancellationToken));

    /// <response code="200">The link's state: <c>phase</c> Waiting, Step (with <c>display</c> and <c>data</c>), Done (with
    /// <c>accountId</c> and <c>renewed</c>) or Failed (with <c>reason</c>), and <c>expiresUtc</c>.</response>
    /// <response code="404">Unknown link, or one that ended more than a minute ago.</response>
    [HttpGet("{linkId:guid}")]
    public async Task<ActionResult<LinkStatus>> Get(Guid linkId, CancellationToken cancellationToken)
    {
        var status = await mediator.Send(new GetLinkQuery(linkId), cancellationToken);
        if (status is null)
        {
            return NotFound();
        }

        if (status is not { Phase: LinkPhase.Done, Renewed: true })
        {
            recorder.LinkPolled(linkId, status.Phase, status.Reason);
        }

        return Ok(status);
    }

    /// <response code="204">Cancelled, or ended already.</response>
    /// <response code="404">Unknown link.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("{linkId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid linkId, CancellationToken cancellationToken) =>
        await mediator.Send(new CancelLinkCommand(linkId), cancellationToken) ? NoContent() : NotFound();

    private IActionResult Answer(StartLinkOutcome outcome) => outcome.Result switch
    {
        StartLinkResult.Started => Ok(new StartedLink(outcome.LinkId!.Value, outcome.ExpiresUtc!.Value)),
        StartLinkResult.Invalid => BadRequest(),
        StartLinkResult.LinkPending => StatusCode(StatusCodes.Status429TooManyRequests, new LinkRefusal(LinkPendingKind)),
        StartLinkResult.HelperUnavailable => Conflict(new LinkRefusal(
            outcome.HelperReason is HelperUnavailableReason.NotConfigured or HelperUnavailableReason.PathNotAbsolute or HelperUnavailableReason.FileMissing
                ? HelperMissingKind
                : HelperRejectedKind,
            outcome.HelperReason?.ToString())),
        StartLinkResult.UnknownAccount => NotFound(),
        StartLinkResult.NotLinkedDeviceAccount => BadRequest(new LinkRefusal(NotLinkedDeviceAccountKind)),
        StartLinkResult.StillLinked => Conflict(new LinkRefusal(StillLinkedKind)),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null),
    };
}
