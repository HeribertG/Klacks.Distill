// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net.Mime;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The owner session: state (anonymous), first-start setup (anonymous, only while no owner exists), sign-in (anonymous, throttled),
/// sign-out of this device (anonymous, always 204; with a valid session it also revokes that session on the server) and password change
/// (signed in; ends every other session, this one stays; its own brake per session). Setup and sign-in open a new server-side session
/// for the device and put only its
/// random id into the cookie. No answer carries a password, a session id or a reason text; 401 on sign-in means "wrong password", 429
/// means "locked, try later" with
/// <c>Retry-After</c> in seconds. A body over <see cref="SessionRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read.
/// The setup answers 409 when an owner exists in the local mode and 404 in the internet mode (the route then does not exist for a
/// caller); in the internet mode a wrong or missing setup code is 403, and 429 with <c>Retry-After</c> while the code is blocked. The
/// internet mode checks the code on its own first: <c>setup/code</c> (anonymous, setup code) answers 204 for the right code, so the page
/// from the setup link goes straight on. The internet mode sets up the authenticator in the setup: <c>setup/authenticator</c> (anonymous,
/// setup code) starts it, the setup confirms
/// it and answers 200 with the first recovery codes. The second factor of a signed-in owner (login design §7.1): its state, the step-up
/// (renews only the freshness of this session), and, behind a fresh sign-in, the set-up, confirmation and removal of the authenticator
/// and new recovery codes; a wrong password or code there is 422 (never 401, which would end the session in the UI). Setup, sign-in,
/// step-up and password change sit behind the flood brake <see cref="SessionRateLimit"/> (internet mode only, 429 with <c>Retry-After</c>).
/// A session restricted to the recovery way gets 202 with the effective time instead of the password change, the authenticator
/// replacement or removal and new recovery codes until the announced change is released (<c>docs/api.md</c>, "Recovery restriction");
/// <c>pending-changes</c> lists the announcements and what the sign-in of this session cancelled, and, from an unrestricted session,
/// cancels them; <c>pending-changes/notice</c> confirms that notice (F47).
/// </summary>
/// <param name="mediator">Dispatches the commands and the query</param>
/// <param name="deployment">The section <c>Distill:Deployment</c>, for the answer of the setup when an owner exists</param>
[ApiController]
[RequestSizeLimit(SessionRequestLimits.MaxBodyBytes)]
[Route("api/session")]
public sealed class SessionController(IMediator mediator, IOptions<DeploymentOptions> deployment) : ControllerBase
{
    private const string CurrentCodeField = nameof(CurrentTotpCodeInput.CurrentCode);

    public const string SecondFactorMissingText = "The authenticator code or a recovery code is required.";

    public const string SetupSecondFactorMissingText = "Set up an authenticator or a passkey.";

    [AllowAnonymous]
    [HttpGet]
    public Task<SessionStateResponse> GetState(CancellationToken cancellationToken) =>
        mediator.Send(new GetSessionStateQuery(User.Identity?.IsAuthenticated == true), cancellationToken);

    [AllowAnonymous]
    [HttpPost("setup")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public async Task<IActionResult> Setup([FromBody] OwnerSetupInput input, CancellationToken cancellationToken)
    {
        var passkey = input.PasskeyCredential is { } credential
            ? new SetupPasskeyAnswer(PasskeyCeremonyCookie.Take(HttpContext), input.PasskeyLabel, credential)
            : null;
        var outcome = await mediator.Send(
            new SetupOwnerCommand(
                input.Password, SignInDeviceReader.Read(HttpContext), input.SetupCode, input.EnrolmentId, input.TotpCode, passkey),
            cancellationToken);
        if (outcome.Result == SetupOwnerResult.Created)
        {
            if (outcome.SessionToken is not null)
            {
                await SignInAsync(outcome.SessionToken);
            }

            return outcome.RecoveryCodes is { } codes ? Ok(new RecoveryCodesResponse(codes)) : NoContent();
        }

        return outcome.Result switch
        {
            SetupOwnerResult.AlreadyExists => deployment.Value.IsInternet ? NotFound() : Conflict(),
            SetupOwnerResult.SetupCodeRefused => StatusCode(StatusCodes.Status403Forbidden),
            SetupOwnerResult.SetupCodeBlocked => TooManyAttempts(outcome.RetryAfter!.Value),
            SetupOwnerResult.SecondFactorMissing => SecondFactorMissing(message: SetupSecondFactorMissingText),
            SetupOwnerResult.NoPendingEnrolment => Conflict(),
            SetupOwnerResult.TotpRefused or SetupOwnerResult.PasskeyRefused => UnprocessableEntity(),
            SetupOwnerResult.InvalidPasskeyLabel => InvalidPasskeyLabel(),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null),
        };
    }

    [AllowAnonymous]
    [HttpPost("setup/code")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public async Task<IActionResult> CheckSetupCode([FromBody] SetupCodeCheckInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new CheckSetupCodeCommand(input.SetupCode, SignInDeviceReader.Read(HttpContext)), cancellationToken);
        return outcome.Result switch
        {
            SecondFactorResult.Done => NoContent(),
            SecondFactorResult.NotPossible or SecondFactorResult.AlreadyExists => NotFound(),
            SecondFactorResult.SetupCodeRefused => StatusCode(StatusCodes.Status403Forbidden),
            SecondFactorResult.SetupCodeBlocked => TooManyAttempts(outcome.RetryAfter!.Value),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    [AllowAnonymous]
    [HttpPost("setup/authenticator")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public async Task<IActionResult> StartSetupAuthenticator([FromBody] SetupTotpEnrolmentInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(
            new StartSetupTotpEnrolmentCommand(input.SetupCode, SignInDeviceReader.Read(HttpContext)), cancellationToken);
        return outcome.Result switch
        {
            SecondFactorResult.Done => Ok(ToResponse(outcome.Enrolment!)),
            SecondFactorResult.NotPossible or SecondFactorResult.AlreadyExists => NotFound(),
            SecondFactorResult.SetupCodeRefused => StatusCode(StatusCodes.Status403Forbidden),
            SecondFactorResult.SetupCodeBlocked => TooManyAttempts(outcome.RetryAfter!.Value),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    [AllowAnonymous]
    [HttpPost("setup/passkey/options")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public async Task<IActionResult> StartSetupPasskey([FromBody] SetupPasskeyOptionsInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new StartSetupPasskeyCommand(input.SetupCode, SignInDeviceReader.Read(HttpContext)), cancellationToken);
        if (outcome is { Result: SecondFactorResult.Done, Ceremony: { } ceremony })
        {
            PasskeyCeremonyCookie.Append(Response, ceremony);
            return Content(ceremony.OptionsJson, MediaTypeNames.Application.Json);
        }

        return outcome.Result switch
        {
            SecondFactorResult.NotPossible or SecondFactorResult.AlreadyExists => NotFound(),
            SecondFactorResult.SetupCodeRefused => StatusCode(StatusCodes.Status403Forbidden),
            SecondFactorResult.SetupCodeBlocked => TooManyAttempts(outcome.RetryAfter!.Value),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public async Task<IActionResult> Login([FromBody] OwnerLoginInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(
            new LoginOwnerCommand(
                input.Password, SignInDeviceReader.Read(HttpContext), OwnerSessionFeature.Of(HttpContext)?.Id, input.TotpCode, input.RecoveryCode),
            cancellationToken);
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
            case OwnerLoginResult.SecondFactorMissing:
                return SecondFactorMissing();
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

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HttpPost("password")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangeOwnerPasswordInput input, CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(HttpContext) is not { } session)
        {
            return Unauthorized();
        }

        var outcome = await mediator.Send(
            new ChangeOwnerPasswordCommand(
                input.CurrentPassword, input.NewPassword, session.Id, SignInDeviceReader.Read(HttpContext), session.RecoveryRestricted),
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
            case ChangeOwnerPasswordResult.Announced:
                return AnnouncedChange.Answer(outcome.EffectiveUtc!.Value);
            default:
                throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null);
        }
    }

    [Authorize]
    [HttpPost("step-up")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public Task<IActionResult> StepUp([FromBody] StepUpInput input, CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var outcome = await mediator.Send(
                new StepUpOwnerCommand(input.Password, input.TotpCode, session.Id, SignInDeviceReader.Read(HttpContext)),
                cancellationToken);
            return outcome.Result == SecondFactorResult.Done ? NoContent() : SecondFactorRefusal(outcome);
        });

    [Authorize]
    [HttpGet("second-factor")]
    public Task<IActionResult> GetSecondFactor(CancellationToken cancellationToken) =>
        WithSessionAsync(async session => Ok(await mediator.Send(new GetSecondFactorStatusQuery(session.AuthMethod), cancellationToken)));

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HttpPost("totp/enrolment")]
    public Task<IActionResult> StartTotpEnrolment(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CurrentTotpCodeInput? input, CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var outcome = await mediator.Send(
                new StartTotpEnrolmentCommand(
                    session.Id, session.AuthMethod, input?.CurrentCode, SignInDeviceReader.Read(HttpContext), session.RecoveryRestricted),
                cancellationToken);
            return outcome.Result == SecondFactorResult.Done
                ? Ok(ToResponse(outcome.Enrolment!))
                : SecondFactorRefusal(outcome, CurrentCodeField);
        });

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HttpPost("totp")]
    public Task<IActionResult> ConfirmTotpEnrolment([FromBody] TotpCodeInput input, CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var outcome = await mediator.Send(
                new ConfirmTotpEnrolmentCommand(input.Code, session.Id, SignInDeviceReader.Read(HttpContext), session.RecoveryRestricted),
                cancellationToken);
            return outcome.Result == SecondFactorResult.Done
                ? Ok(new RecoveryCodesResponse(outcome.RecoveryCodes!))
                : SecondFactorRefusal(outcome);
        });

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HttpPost("totp/disable")]
    public Task<IActionResult> DisableTotp([FromBody] TotpCodeInput input, CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var outcome = await mediator.Send(
                new DisableTotpCommand(input.Code, session.Id, SignInDeviceReader.Read(HttpContext), session.RecoveryRestricted),
                cancellationToken);
            return outcome.Result == SecondFactorResult.Done ? NoContent() : SecondFactorRefusal(outcome);
        });

    [Authorize(Policy = FreshSignInRequirement.PolicyName)]
    [HttpPost("recovery-codes")]
    public Task<IActionResult> RenewRecoveryCodes(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CurrentTotpCodeInput? input, CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            var outcome = await mediator.Send(
                new RenewRecoveryCodesCommand(
                    session.Id, session.AuthMethod, input?.CurrentCode, SignInDeviceReader.Read(HttpContext), session.RecoveryRestricted),
                cancellationToken);
            return outcome.Result == SecondFactorResult.Done
                ? Ok(new RecoveryCodesResponse(outcome.RecoveryCodes!))
                : SecondFactorRefusal(outcome, CurrentCodeField);
        });

    [Authorize]
    [HttpGet("pending-changes")]
    public Task<IActionResult> GetPendingChanges(CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
            Ok(await mediator.Send(new ListPendingSecurityChangesQuery(session.Id, session.RecoveryRestricted), cancellationToken)));

    [Authorize]
    [HttpDelete("pending-changes/notice")]
    public Task<IActionResult> AcknowledgeSignInCancelNotice(CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            await mediator.Send(new AcknowledgeSignInCancelNoticeCommand(session.Id), cancellationToken);
            return NoContent();
        });

    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpDelete("pending-changes")]
    public Task<IActionResult> CancelPendingChanges(CancellationToken cancellationToken) =>
        WithSessionAsync(async session =>
        {
            await mediator.Send(
                new CancelPendingSecurityChangesCommand(session.Id, session.AuthMethod, SignInDeviceReader.Read(HttpContext)),
                cancellationToken);
            return NoContent();
        });

    [AllowAnonymous]
    [HttpPost("pending-changes/cancel")]
    [EnableRateLimiting(SessionRateLimit.PolicyName)]
    public async Task<IActionResult> CancelPendingChangesWithCode([FromBody] TotpCodeInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(
            new CancelPendingChangesWithCodeCommand(input.Code, SignInDeviceReader.Read(HttpContext)), cancellationToken);
        return outcome.Result == SecondFactorResult.Done ? NoContent() : SecondFactorRefusal(outcome, nameof(TotpCodeInput.Code));
    }

    private Task<IActionResult> WithSessionAsync(Func<ValidatedOwnerSession, Task<IActionResult>> action) =>
        OwnerSessionFeature.Of(HttpContext) is { } session ? action(session) : Task.FromResult<IActionResult>(Unauthorized());

    private IActionResult SecondFactorRefusal(SecondFactorOutcome outcome, string codeField = nameof(OwnerLoginInput.TotpCode)) =>
        outcome.Result switch
        {
            SecondFactorResult.Refused => UnprocessableEntity(),
            SecondFactorResult.Locked => TooManyAttempts(outcome.RetryAfter!.Value),
            SecondFactorResult.CodeMissing => SecondFactorMissing(codeField),
            SecondFactorResult.NotPossible => Conflict(),
            SecondFactorResult.NoPendingEnrolment => NotFound(),
            SecondFactorResult.SetupRequired => Unauthorized(),
            SecondFactorResult.Announced => AnnouncedChange.Answer(outcome.EffectiveUtc!.Value),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null),
        };

    private ActionResult InvalidPasskeyLabel()
    {
        ModelState.AddModelError(nameof(OwnerSetupInput.PasskeyLabel), PasskeysController.PasskeyLabelText);
        return ValidationProblem(ModelState);
    }

    private ActionResult SecondFactorMissing(string codeField = nameof(OwnerLoginInput.TotpCode), string message = SecondFactorMissingText)
    {
        ModelState.AddModelError(codeField, message);
        return ValidationProblem(ModelState);
    }

    private static TotpEnrolmentResponse ToResponse(PendingTotpEnrolment enrolment) =>
        new(enrolment.Base32Secret, Totp.OtpAuthUri(enrolment.Base32Secret), enrolment.ExpiresUtc, enrolment.EnrolmentId);

    private Task SignInAsync(string sessionToken) => HttpContext.SignInOwnerAsync(sessionToken);

    private StatusCodeResult TooManyAttempts(TimeSpan retryAfter)
    {
        Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return StatusCode(StatusCodes.Status429TooManyRequests);
    }
}
