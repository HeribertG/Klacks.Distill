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
/// The list of approved private destinations of the internet mode: the addresses and networks in a private range that the mail
/// connection and the AI clients may connect to. Reading needs the session. The look-up and every change need a fresh sign-in in an
/// unrestricted session, follow the lock of the AI provider settings (403 <c>providerSettingsLocked</c>), and exist in the internet
/// mode only (409 with the name of the result). A refused entry is a 400 with the key of the reason (nothing of the body repeated),
/// a full list a 409, an unknown id a 404; a body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it
/// is read. Every change writes a row of the sign-in log, which notifies the owner.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/private-destinations")]
public sealed class PrivateDestinationsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<PrivateDestinationsSummary> Get(CancellationToken cancellationToken) =>
        mediator.Send(new GetPrivateDestinationsQuery(), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HttpPost("resolve")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> LookUp([FromBody] PrivateDestinationLookupInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new LookUpPrivateDestinationQuery(input), cancellationToken);
        switch (result.Outcome)
        {
            case PrivateDestinationLookupOutcome.Listed:
                return Ok(new PrivateDestinationCandidates(result.Candidates));
            case PrivateDestinationLookupOutcome.NotAvailableInLocalMode:
                return Conflict(new PrivateDestinationRefusal(result.Outcome.ToString()));
            default:
                ModelState.AddModelError(PrivateDestinationErrorTexts.DestinationKey, PrivateDestinationErrorTexts.DestinationNotValid);
                return ValidationProblem(ModelState);
        }
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HttpPost]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Add([FromBody] PrivateDestinationInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new AddPrivateDestinationCommand(input, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
            cancellationToken);
        return result.Outcome == PrivateDestinationWriteOutcome.Saved
            ? StatusCode(StatusCodes.Status201Created, result.Entry)
            : Refused(result.Outcome);
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HttpPut("{id:guid}")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Update(Guid id, [FromBody] PrivateDestinationChangeInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new UpdatePrivateDestinationCommand(id, input, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
            cancellationToken);
        return result.Outcome == PrivateDestinationWriteOutcome.Saved ? Ok(result.Entry) : Refused(result.Outcome);
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [ProviderSettingsLock]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new DeletePrivateDestinationCommand(id, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
            cancellationToken);
        return result.Outcome == PrivateDestinationWriteOutcome.Saved ? NoContent() : Refused(result.Outcome);
    }

    private IActionResult Refused(PrivateDestinationWriteOutcome outcome)
    {
        (string Key, string Text)? refusal = outcome switch
        {
            PrivateDestinationWriteOutcome.NetworkNotValid =>
                (PrivateDestinationErrorTexts.NetworkKey, PrivateDestinationErrorTexts.NetworkNotValid),
            PrivateDestinationWriteOutcome.NetworkNotPrivate =>
                (PrivateDestinationErrorTexts.NetworkNotPrivateKey, PrivateDestinationErrorTexts.NetworkNotPrivate),
            PrivateDestinationWriteOutcome.NetworkNeverApprovable =>
                (PrivateDestinationErrorTexts.NetworkNeverApprovableKey, PrivateDestinationErrorTexts.NetworkNeverApprovable),
            PrivateDestinationWriteOutcome.NetworkTaken =>
                (PrivateDestinationErrorTexts.NetworkTakenKey, PrivateDestinationErrorTexts.NetworkTaken),
            PrivateDestinationWriteOutcome.PortNotValid =>
                (PrivateDestinationErrorTexts.PortKey, PrivateDestinationErrorTexts.PortNotValid),
            PrivateDestinationWriteOutcome.PortRequired =>
                (PrivateDestinationErrorTexts.PortRequiredKey, PrivateDestinationErrorTexts.PortRequired),
            PrivateDestinationWriteOutcome.NoteNotValid =>
                (PrivateDestinationErrorTexts.NoteKey, PrivateDestinationErrorTexts.NoteNotValid),
            _ => null,
        };
        if (refusal is { } named)
        {
            ModelState.AddModelError(named.Key, named.Text);
            return ValidationProblem(ModelState);
        }

        return outcome == PrivateDestinationWriteOutcome.NotFound
            ? NotFound()
            : Conflict(new PrivateDestinationRefusal(outcome.ToString()));
    }
}
