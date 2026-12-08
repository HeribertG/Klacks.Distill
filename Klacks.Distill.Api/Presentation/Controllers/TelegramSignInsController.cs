// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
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
/// The Telegram sign-in in steps (design 4.2 and 7.4): start for a new account or to renew one, send the code, ask for a new code, send
/// the two-step password, cancel. Every route is a POST behind the owner session and the request guard header; a body over
/// <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read. Nothing is sent to Telegram before the body is
/// valid. A 422 carries only <c>{ "kind": … }</c> of Distill's own refusal kinds; no answer carries Telegram's text, the code, the
/// password, the api_hash or the phone number. A Retry-After is at most <see cref="SecretRequestLimits.MaxRetryAfterSeconds"/> seconds;
/// a 429 has no body, unless the wait is longer than that cap: then its body is <c>{ "kind": "TryMuchLater" }</c>,
/// so the client does not offer an automatic retry; a start's 429 because two sign-ins already wait has the body
/// <c>{ "kind": "TooManyWaiting" }</c> and no Retry-After. A 502 has no body, except when the sign-in ended after Telegram may have
/// authorized its session and Distill could neither store it nor confirm its log-out: then <c>{ "kind": "SessionMayRemain" }</c>
/// (the user should look in Telegram under Settings › Devices for the Distill device and end it there). A renewal's 200 carries
/// <c>X-Distill-Remote-Logout: done | failed</c> (<see cref="RemoteLogoutHeaders"/>), like the removal of an account; a first sign-in
/// has no such header. Every answer of the code, resend and password routes except a 404 carries
/// <c>X-Distill-Sign-In: waiting | ended</c> (<see cref="SignInStateHeaders"/>), read from the store after the step; the start routes
/// and cancel never carry it.
/// </summary>
/// <param name="mediator">Dispatches the commands</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/telegram-sign-ins")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class TelegramSignInsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    /// <response code="200">Code sent. Body: <c>signInId</c>, <c>codeDelivery</c>, <c>expiresUtc</c>, <c>resendAfterSeconds</c>. This route
    /// never answers 200 for a session Telegram signed in without a code: only the renewal route does.</response>
    /// <response code="201">Telegram signed the session in without a code and the account was created (body as for the code); when a
    /// Distill account of that Telegram user exists already, the same shortcut answers 422 <c>AccountAlreadyExists</c> instead.</response>
    /// <response code="400">Malformed body, an unknown icon key, or a given name that is empty after cleaning; nothing was sent to Telegram.</response>
    /// <response code="422">Body <c>{ kind }</c>: ApiCredentialsInvalid, ApiIdPublished, PhoneNumberInvalid, PhoneNumberBanned, NotRegistered,
    /// EmailLoginRequired (and AccountAlreadyExists when Telegram signed the session in without a code).</response>
    /// <response code="429">Two sign-ins are already waiting (body <c>{ "kind": "TooManyWaiting" }</c>, no Retry-After), or Telegram asked
    /// to wait (header Retry-After), also when it asked an earlier sign-in to wait and that wait still runs: then nothing is sent to
    /// Telegram (the same for the renewal route).</response>
    /// <response code="502">Telegram could not be reached or failed.</response>
    [HttpPost]
    public async Task<IActionResult> Start([FromBody] TelegramSignInInput input, CancellationToken cancellationToken) =>
        Started(await mediator.Send(new StartTelegramSignInCommand(input, null, input.PhoneNumber), cancellationToken));

    /// <response code="200">Code sent for the renewal; same body as a start. Also 200 with the renewal's body
    /// (<c>accountId</c>, <c>renewed</c> true, <c>displayName</c>) and <c>X-Distill-Remote-Logout</c> when Telegram signed the session in
    /// without a code; the body tells the two apart.</response>
    /// <response code="400">Malformed body, or the account is not a Telegram account.</response>
    /// <response code="404">No account has this id.</response>
    /// <response code="409">A sign-in for this account is already waiting; nothing was sent to Telegram.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("accounts/{accountId:guid}")]
    public async Task<IActionResult> Renew(Guid accountId, [FromBody] TelegramRenewSignInInput input, CancellationToken cancellationToken) =>
        Started(await mediator.Send(new StartTelegramSignInCommand(null, accountId, input.PhoneNumber), cancellationToken));

    /// <response code="201">New account. Body: <c>accountId</c>, <c>renewed</c> (false), <c>displayName</c>.</response>
    /// <response code="200">Renewed. Same body, <c>renewed</c> true; header <c>X-Distill-Remote-Logout: done | failed</c> says whether the
    /// replaced session was ended at Telegram (a failure there does not undo the renewal).</response>
    /// <response code="202">The two-step password is needed next. Body: <c>{ "next": "Password" }</c>.</response>
    /// <response code="409">The sign-in waits for the password.</response>
    /// <response code="410">The code or the sign-in expired; it ended.</response>
    /// <response code="404">Unknown sign-in, or one that ended.</response>
    [HttpPost("{signInId:guid}/code")]
    public async Task<IActionResult> SubmitCode(Guid signInId, [FromBody] TelegramCodeInput input, CancellationToken cancellationToken) =>
        Stepped(await mediator.Send(new SubmitTelegramCodeCommand(signInId, input.Code), cancellationToken));

    /// <response code="200">A new code was sent. Body: <c>resendAfterSeconds</c>, the wait before the next one may be asked for.</response>
    /// <response code="404">Unknown, ended or expired sign-in.</response>
    /// <response code="409">The sign-in waits for the password; nothing was sent to Telegram and it stays. Or, with the body
    /// <c>{ "kind": "NoFurtherDelivery" }</c>: Telegram has no further way to deliver a code; the sign-in stays and the code already
    /// sent stays valid.</response>
    /// <response code="429">Too early (header Retry-After with the seconds left) or Telegram asked to wait; the sign-in stays.</response>
    /// <response code="502">Telegram could not be reached or failed; the sign-in always ended (its new session was logged out, or the
    /// body is <c>{ "kind": "SessionMayRemain" }</c>).</response>
    [HttpPost("{signInId:guid}/code/resend")]
    public async Task<IActionResult> Resend(Guid signInId, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new ResendTelegramCodeCommand(signInId), cancellationToken);
        if (outcome.Result != ResendTelegramCodeResult.UnknownSignIn)
        {
            WriteSignInState(outcome.State);
        }

        return outcome.Result switch
        {
            ResendTelegramCodeResult.Resent => Ok(new TelegramCodeResent(TelegramDefaults.CodeResendAfterSeconds)),
            ResendTelegramCodeResult.UnknownSignIn => NotFound(),
            ResendTelegramCodeResult.TooEarly or ResendTelegramCodeResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
            ResendTelegramCodeResult.TelegramUnavailable => EmptyBadGateway(),
            ResendTelegramCodeResult.SessionMayRemain => SessionMayRemain(),
            ResendTelegramCodeResult.WrongPhase => Conflict(),
            ResendTelegramCodeResult.NoFurtherDelivery =>
                StatusCode(StatusCodes.Status409Conflict, new TelegramSignInRefused(TelegramSignInRefusal.NoFurtherDelivery)),
            _ => throw new ArgumentOutOfRangeException(nameof(signInId), outcome.Result, null),
        };
    }

    /// <response code="201">New account (as for the code).</response>
    /// <response code="200">Renewed.</response>
    /// <response code="409">The sign-in is not waiting for the password.</response>
    [HttpPost("{signInId:guid}/password")]
    public async Task<IActionResult> SubmitPassword(Guid signInId, [FromBody] TelegramPasswordInput input, CancellationToken cancellationToken) =>
        Stepped(await mediator.Send(new SubmitTelegramPasswordCommand(signInId, input.Password), cancellationToken));

    /// <response code="204">Cancelled.</response>
    /// <response code="404">Unknown or ended sign-in.</response>
    [HttpPost("{signInId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid signInId, CancellationToken cancellationToken) =>
        await mediator.Send(new CancelTelegramSignInCommand(signInId), cancellationToken) ? NoContent() : NotFound();

    private IActionResult Started(StartTelegramSignInOutcome outcome) => outcome.Result switch
    {
        StartTelegramSignInResult.Started => Ok(outcome.Started),
        StartTelegramSignInResult.Completed => Submitted(outcome.Completion!),
        StartTelegramSignInResult.TooManyPending =>
            StatusCode(StatusCodes.Status429TooManyRequests, new TelegramSignInRefused(TelegramSignInRefusal.TooManyWaiting)),
        StartTelegramSignInResult.AlreadyRenewing => EmptyConflict(),
        StartTelegramSignInResult.UnknownAccount => NotFound(),
        StartTelegramSignInResult.NotTelegramAccount or StartTelegramSignInResult.InvalidName => BadRequest(),
        StartTelegramSignInResult.Refused => UnprocessableEntity(new TelegramSignInRefused(outcome.Refusal!.Value)),
        StartTelegramSignInResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
        StartTelegramSignInResult.TelegramUnavailable => EmptyBadGateway(),
        StartTelegramSignInResult.SessionMayRemain => SessionMayRemain(),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null),
    };

    private IActionResult Submitted(SubmitTelegramSignInOutcome outcome) => outcome.Result switch
    {
        SubmitTelegramSignInResult.Created => AccountCreated(outcome),
        SubmitTelegramSignInResult.Renewed => Renewed(outcome),
        SubmitTelegramSignInResult.PasswordRequired => StatusCode(StatusCodes.Status202Accepted, new TelegramSignInNext(TelegramSignInNext.Password)),
        SubmitTelegramSignInResult.Refused => UnprocessableEntity(new TelegramSignInRefused(outcome.Refusal!.Value)),
        SubmitTelegramSignInResult.Expired => StatusCode(StatusCodes.Status410Gone),
        SubmitTelegramSignInResult.UnknownSignIn => NotFound(),
        SubmitTelegramSignInResult.WrongPhase => Conflict(),
        SubmitTelegramSignInResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
        SubmitTelegramSignInResult.TelegramUnavailable => EmptyBadGateway(),
        SubmitTelegramSignInResult.SessionMayRemain => SessionMayRemain(),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null),
    };

    private ObjectResult AccountCreated(SubmitTelegramSignInOutcome outcome)
    {
        recorder.AccountSaved(SourceKind.Telegram);
        return StatusCode(StatusCodes.Status201Created, outcome.Completed);
    }

    private IActionResult Stepped(SubmitTelegramSignInOutcome outcome)
    {
        if (outcome.Result != SubmitTelegramSignInResult.UnknownSignIn)
        {
            WriteSignInState(outcome.State);
        }

        return Submitted(outcome);
    }

    private void WriteSignInState(TelegramSignInState? state)
    {
        if (state is { } known)
        {
            Response.Headers[SignInStateHeaders.HeaderName] =
                known == TelegramSignInState.Waiting ? SignInStateHeaders.Waiting : SignInStateHeaders.Ended;
        }
    }

    private OkObjectResult Renewed(SubmitTelegramSignInOutcome outcome)
    {
        if (outcome.RemoteLogout != RemoteLogoutResult.NotNeeded)
        {
            Response.Headers[RemoteLogoutHeaders.HeaderName] =
                outcome.RemoteLogout == RemoteLogoutResult.Done ? RemoteLogoutHeaders.Done : RemoteLogoutHeaders.Failed;
        }

        return Ok(outcome.Completed);
    }

    private EmptyResult EmptyConflict()
    {
        Response.StatusCode = StatusCodes.Status409Conflict;
        return new EmptyResult();
    }

    private EmptyResult EmptyBadGateway()
    {
        Response.StatusCode = StatusCodes.Status502BadGateway;
        return new EmptyResult();
    }

    private ObjectResult SessionMayRemain() =>
        StatusCode(StatusCodes.Status502BadGateway, new TelegramSignInRefused(TelegramSignInRefusal.SessionMayRemain));

    private IActionResult TooManyRequests(int? retryAfterSeconds)
    {
        if (retryAfterSeconds is { } seconds)
        {
            Response.Headers.RetryAfter = Math.Clamp(seconds, 0, SecretRequestLimits.MaxRetryAfterSeconds).ToString(CultureInfo.InvariantCulture);
            if (seconds > SecretRequestLimits.MaxRetryAfterSeconds)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new TelegramSignInRefused(TelegramSignInRefusal.TryMuchLater));
            }
        }

        Response.StatusCode = StatusCodes.Status429TooManyRequests;
        return new EmptyResult();
    }
}
