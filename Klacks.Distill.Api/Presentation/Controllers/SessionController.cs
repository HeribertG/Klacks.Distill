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
/// sign-out (anonymous, always 204; with a valid session it also ends every session on the server) and password change (signed in).
/// No answer carries a password, a stamp or a reason text; 401 on sign-in means "wrong password", 429 means "locked, try later" with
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
        var outcome = await mediator.Send(new SetupOwnerCommand(input.Password, input.SetupCode), cancellationToken);
        if (outcome.Result == SetupOwnerResult.Created)
        {
            await SignInAsync(outcome.SecurityStamp!);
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
        var outcome = await mediator.Send(new LoginOwnerCommand(input.Password), cancellationToken);
        switch (outcome.Result)
        {
            case OwnerLoginResult.SignedIn:
                await SignInAsync(outcome.SecurityStamp!);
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
        if (User.Identity?.IsAuthenticated == true)
        {
            await mediator.Send(new SignOutOwnerCommand(), cancellationToken);
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [Authorize]
    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangeOwnerPasswordInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new ChangeOwnerPasswordCommand(input.CurrentPassword, input.NewPassword), cancellationToken);
        switch (outcome.Result)
        {
            case ChangeOwnerPasswordResult.Changed:
                await SignInAsync(outcome.SecurityStamp!);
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

    private Task SignInAsync(string securityStamp) =>
        HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            OwnerPrincipalFactory.Create(securityStamp),
            new AuthenticationProperties { IsPersistent = true });

    private StatusCodeResult TooManyAttempts(TimeSpan retryAfter)
    {
        Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return StatusCode(StatusCodes.Status429TooManyRequests);
    }
}
