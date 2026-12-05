// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The owner session: state (anonymous), first-start setup (anonymous, only while no owner exists), sign-in (anonymous, throttled),
/// sign-out of this device (anonymous, always 204; with a valid session it also revokes that session on the server) and password change
/// (signed in; ends every other session, this one stays; its own brake per session). Setup and sign-in open a new server-side session for the device and put only its
/// random id into the cookie. No answer carries a password, a session id or a reason text; 401 on sign-in means "wrong password", 429 means "locked, try later" with
/// <c>Retry-After</c> in seconds. A body over <see cref="SessionRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read.
/// The setup answers 409 when an owner exists in the local mode and 404 in the internet mode (the route then does not exist for a
/// caller); in the internet mode a wrong or missing setup code is 403, and 429 with <c>Retry-After</c> while the code is blocked.
/// </summary>
/// <param name="mediator">Dispatches the commands and the query</param>
/// <param name="deployment">The section <c>Distill:Deployment</c>, for the answer of the setup when an owner exists</param>
[ApiController]
[RequestSizeLimit(SessionRequestLimits.MaxBodyBytes)]
[Route("api/session")]
public sealed class SessionController(IMediator mediator, IOptions<DeploymentOptions> deployment) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public Task<SessionStateResponse> GetState(CancellationToken cancellationToken) =>
        mediator.Send(new GetSessionStateQuery(User.Identity?.IsAuthenticated == true), cancellationToken);

    [AllowAnonymous]
    [HttpPost("setup")]
    public async Task<IActionResult> Setup([FromBody] OwnerSetupInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(
            new SetupOwnerCommand(input.Password, SignInDeviceReader.Read(HttpContext), input.SetupCode), cancellationToken);
        if (outcome.Result == SetupOwnerResult.Created)
        {
            if (outcome.SessionToken is not null)
            {
                await SignInAsync(outcome.SessionToken);
            }

            return NoContent();
        }

        return outcome.Result switch
        {
            SetupOwnerResult.AlreadyExists => deployment.Value.IsInternet ? NotFound() : Conflict(),
            SetupOwnerResult.SetupCodeRefused => StatusCode(StatusCodes.Status403Forbidden),
            SetupOwnerResult.SetupCodeBlocked => TooManyAttempts(outcome.RetryAfter!.Value),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null),
        };
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] OwnerLoginInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new LoginOwnerCommand(input.Password, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id), cancellationToken);
        switch (outcome.Result)
        {
            case OwnerLoginResult.SignedIn:
                await SignInAsync(outcome.SessionToken!);
                return NoContent();
            case OwnerLoginResult.WrongPassword:
                return Unauthorized();
            case OwnerLoginResult.Locked:
                return TooManyAttempts(outcome.RetryAfter!.Value);
            case OwnerLoginResult.SetupRequired:
                return Conflict();
            default:
                throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null);
        }
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(HttpContext) is { } session)
        {
            await mediator.Send(new SignOutOwnerCommand(session.Id, SignInDeviceReader.Read(HttpContext)), cancellationToken);
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [Authorize]
    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangeOwnerPasswordInput input, CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(HttpContext) is not { } session)
        {
            return Unauthorized();
        }

        var outcome = await mediator.Send(
            new ChangeOwnerPasswordCommand(input.CurrentPassword, input.NewPassword, session.Id, SignInDeviceReader.Read(HttpContext)),
            cancellationToken);
        switch (outcome.Result)
        {
            case ChangeOwnerPasswordResult.Changed:
                return NoContent();
            case ChangeOwnerPasswordResult.WrongPassword:
                return UnprocessableEntity();
            case ChangeOwnerPasswordResult.Locked:
                return TooManyAttempts(outcome.RetryAfter!.Value);
            case ChangeOwnerPasswordResult.SetupRequired:
                return Unauthorized();
            default:
                throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null);
        }
    }

    private Task SignInAsync(string sessionToken) =>
        HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            OwnerPrincipalFactory.Create(sessionToken),
            new AuthenticationProperties { IsPersistent = true });

    private StatusCodeResult TooManyAttempts(TimeSpan retryAfter)
    {
        Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return StatusCode(StatusCodes.Status429TooManyRequests);
    }
}
