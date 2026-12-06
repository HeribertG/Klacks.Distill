// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net.Mime;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The passkeys of the owner (login design §5), only in the internet mode; every route answers 404 in the local mode. A ceremony starts
/// with an options route, which answers the WebAuthn options as JSON and binds the ceremony to this browser with the HttpOnly cookie
/// <see cref="PasskeyCookie.Name"/>; the answer route reads and deletes that cookie. Anonymous: the sign-in without a user name
/// (<c>passkey/options</c>, <c>passkey</c>), behind the flood brake; a refused answer is 401, a locked passkey way 429 with
/// <c>Retry-After</c>, a missing owner 409. Signed in: the passkey step-up (<c>step-up/passkey/options</c>, <c>step-up/passkey</c>;
/// 404 without a passkey, a refused answer 422, never 401), the list, a new passkey (fresh sign-in; 400 for a bad label, 422 for a
/// refused answer, 409 at the limit), a new label (400, 404), the removal (fresh sign-in, ends every other session) and lifting every
/// lock of the sign-in brake (<c>DELETE locks</c>, only with a passkey proof of this session within the freshness time; 409 for a
/// session opened with a recovery code). No answer
/// carries a credential id, a public key or the ceremony id.
/// </summary>
/// <param name="mediator">Dispatches the commands and queries</param>
/// <param name="deployment">The deployment mode</param>
[ApiController]
[RequestSizeLimit(SessionRequestLimits.MaxBodyBytes)]
[Route("api/session")]
public sealed class PasskeysController(IMediator mediator, IOptions<DeploymentOptions> deployment) : ControllerBase
{
    public static readonly string PasskeyLabelText =
        $"The label must not be empty, at most {PasskeyDefaults.LabelMaxLength} characters, without control characters.";

    [AllowAnonymous]
    [HttpPost("passkey/options")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public Task<IActionResult> StartSignIn(CancellationToken cancellationToken) =>
        InternetOnlyAsync(async () => Started(await mediator.Send(new StartPasskeySignInCommand(), cancellationToken)));

    [AllowAnonymous]
    [HttpPost("passkey")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public Task<IActionResult> SignIn([FromBody] PasskeyCredentialInput input, CancellationToken cancellationToken) =>
        InternetOnlyAsync(async () =>
        {
            var outcome = await mediator.Send(
                new CompletePasskeySignInCommand(
                    TakeCeremonyId(), input.Credential, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id),
                cancellationToken);
            if (outcome.Result != PasskeyResult.Done)
            {
                return outcome.Result == PasskeyResult.Refused ? Unauthorized() : Refusal(outcome);
            }

            await HttpContext.SignInOwnerAsync(outcome.SessionToken!);
            return NoContent();
        });

    [HttpPost("step-up/passkey/options")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public Task<IActionResult> StartStepUp(CancellationToken cancellationToken) =>
        WithSessionAsync(async session => Started(await mediator.Send(new StartPasskeyStepUpCommand(session.Id), cancellationToken)));

    [HttpPost("step-up/passkey")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public Task<IActionResult> StepUp([FromBody] PasskeyCredentialInput input, CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var outcome = await mediator.Send(
                new PasskeyStepUpCommand(
                    TakeCeremonyId(), input.Credential, session.Id, SignInDeviceReader.Read(HttpContext), session.RecoveryRestricted),
                cancellationToken);
            return outcome.Result == PasskeyResult.Done ? NoContent() : Refusal(outcome);
        });

    [HttpGet("passkeys")]
    public Task<IActionResult> List(CancellationToken cancellationToken) =>
        InternetOnlyAsync(async () => Ok(await mediator.Send(new ListPasskeysQuery(), cancellationToken)));

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HttpPost("passkeys/options")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public Task<IActionResult> StartRegistration(CancellationToken cancellationToken) =>
        WithSessionAsync(async session => Started(await mediator.Send(new StartPasskeyRegistrationCommand(session.Id), cancellationToken)));

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HttpPost("passkeys")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public Task<IActionResult> Register([FromBody] PasskeyCredentialInput input, CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var outcome = await mediator.Send(
                new CompletePasskeyRegistrationCommand(
                    TakeCeremonyId(), input.Label, input.Credential, session.Id, SignInDeviceReader.Read(HttpContext), session.RecoveryRestricted),
                cancellationToken);
            return outcome.Result == PasskeyResult.Done ? StatusCode(StatusCodes.Status201Created, outcome.Passkey) : Refusal(outcome);
        });

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("passkeys/{id:guid}")]
    public Task<IActionResult> Rename(Guid id, [FromBody] PasskeyLabelInput input, CancellationToken cancellationToken) =>
        InternetOnlyAsync(async () =>
        {
            var outcome = await mediator.Send(new RenamePasskeyCommand(id, input.Label), cancellationToken);
            return outcome.Result == PasskeyResult.Done ? NoContent() : Refusal(outcome);
        });

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HttpDelete("passkeys/{id:guid}")]
    public Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var outcome = await mediator.Send(
                new RemovePasskeyCommand(id, session.Id, SignInDeviceReader.Read(HttpContext), session.RecoveryRestricted), cancellationToken);
            return outcome.Result == PasskeyResult.Done ? NoContent() : Refusal(outcome);
        });

    [Authorize(Policy = FreshSignInRequirement.PasskeyPolicyName)]
    [HttpDelete("locks")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public Task<IActionResult> LiftLocks(CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var lifted = await mediator.Send(
                new LiftSignInLocksCommand(session.Id, session.RecoveryRestricted, SignInDeviceReader.Read(HttpContext)), cancellationToken);
            return lifted ? NoContent() : Conflict();
        });

    private Task<IActionResult> InternetOnlyAsync(Func<Task<IActionResult>> action) =>
        deployment.Value.IsInternet ? action() : Task.FromResult<IActionResult>(NotFound());

    private Task<IActionResult> WithSessionAsync(Func<ValidatedOwnerSession, Task<IActionResult>> action) =>
        InternetOnlyAsync(() =>
            OwnerSessionFeature.Of(HttpContext) is { } session ? action(session) : Task.FromResult<IActionResult>(Unauthorized()));

    private IActionResult Started(PasskeyOutcome outcome)
    {
        if (outcome.Ceremony is not { } ceremony)
        {
            return Refusal(outcome);
        }

        Response.Cookies.Append(PasskeyCookie.Name, ceremony.CeremonyId, CookieOptions(TimeSpan.FromMinutes(PasskeyDefaults.CeremonyMinutes)));
        return Content(ceremony.OptionsJson, MediaTypeNames.Application.Json);
    }

    private string? TakeCeremonyId()
    {
        var id = Request.Cookies[PasskeyCookie.Name];
        Response.Cookies.Delete(PasskeyCookie.Name, CookieOptions(null));
        return id;
    }

    private IActionResult Refusal(PasskeyOutcome outcome)
    {
        switch (outcome.Result)
        {
            case PasskeyResult.Refused:
                return UnprocessableEntity();
            case PasskeyResult.Locked:
                Response.Headers.RetryAfter = ((int)Math.Ceiling(outcome.RetryAfter!.Value.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                return StatusCode(StatusCodes.Status429TooManyRequests);
            case PasskeyResult.SetupRequired:
            case PasskeyResult.LimitReached:
                return Conflict();
            case PasskeyResult.InvalidLabel:
                ModelState.AddModelError(nameof(PasskeyLabelInput.Label), PasskeyLabelText);
                return ValidationProblem(ModelState);
            case PasskeyResult.NotFound:
                return NotFound();
            case PasskeyResult.Announced:
                return AnnouncedChange.Answer(outcome.EffectiveUtc!.Value);
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null);
        }
    }

    private static CookieOptions CookieOptions(TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = PasskeyCookie.Path,
        IsEssential = true,
        MaxAge = maxAge,
    };
}
