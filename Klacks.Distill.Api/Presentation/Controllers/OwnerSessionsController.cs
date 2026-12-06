// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The signed-in devices of the owner (the active server-side sessions): list them, sign one out, sign out everywhere. The owner's
/// session is required. A revoked session fails on its next request; when the asking device signs itself out, its cookie is deleted in
/// the same answer. No answer carries a session id of a cookie or its hash.
/// </summary>
/// <param name="mediator">Dispatches the commands and the query</param>
[ApiController]
[Route("api/session/devices")]
public sealed class OwnerSessionsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OwnerSessionResource>>> List(CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(HttpContext) is not { } session)
        {
            return Unauthorized();
        }

        return Ok(await mediator.Send(new ListOwnerSessionsQuery(session.Id), cancellationToken));
    }

    /// <response code="204">Signed out; the cookie is deleted when it was the asking device.</response>
    /// <response code="404">No active session has this id.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> SignOutDevice(Guid id, CancellationToken cancellationToken)
    {
        if (!await mediator.Send(new RevokeOwnerSessionCommand(id, SignInDeviceReader.Read(HttpContext)), cancellationToken))
        {
            return NotFound();
        }

        if (OwnerSessionFeature.Of(HttpContext)?.Id == id)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        return NoContent();
    }

    /// <response code="204">Every session is revoked, this one included; the cookie is deleted.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete]
    public async Task<IActionResult> SignOutEverywhere(CancellationToken cancellationToken)
    {
        await mediator.Send(
            new SignOutEverywhereCommand(OwnerSessionFeature.Of(HttpContext)?.Id, SignInDeviceReader.Read(HttpContext)), cancellationToken);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}
