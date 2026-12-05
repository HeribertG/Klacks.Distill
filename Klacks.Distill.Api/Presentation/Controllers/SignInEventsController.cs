// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The sign-in log of the owner (page "Sicherheit / Anmeldungen"), one page at a time, the newest first. The owner's session is
/// required. No answer carries a session id, a password, a code or a User-Agent.
/// </summary>
/// <param name="mediator">Dispatches the query</param>
[ApiController]
[Route("api/session/events")]
public sealed class SignInEventsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedList<SignInEventResource>>> List(
        [FromQuery] SignInEventListFilter filter, CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(HttpContext) is not { } session)
        {
            return Unauthorized();
        }

        return Ok(await mediator.Send(new ListSignInEventsQuery(filter, session.Id), cancellationToken));
    }
}
