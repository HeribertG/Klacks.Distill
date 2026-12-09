// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Microsoft sign-in by device code: start for a new account, start to renew the sign-in of an existing Microsoft account, start the
/// setup of the open links in Outlook of an existing Microsoft account, and complete. Start answers the user code and Microsoft's page, never the device code. Complete asks Microsoft at most once per call
/// and answers 202 while the user has not finished; the caller calls again after the interval. When Microsoft issued the tokens,
/// the login is tried once at the Microsoft mail server before anything is saved. No response carries a code or a token except the
/// start response, which carries the user code and the verification address. Failures carry only the status code (ASP.NET Core problem
/// details without exception text). Every route is a POST: the request guard demands the header <c>X-Distill-Request: 1</c> and
/// answers 403 with an empty body when it is missing or when the browser marks the request cross-site.
/// </summary>
/// <param name="mediator">Dispatches the commands</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/microsoft-sign-ins")]
public sealed class MicrosoftSignInsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    /// <summary>
    /// Starts the sign-in of a new Microsoft mailbox. Body: <c>displayName</c> (required, at most 200 characters) and
    /// <c>mailboxAddress</c> (required, an address without spaces or control characters, at most 200 characters). Nothing is sent to
    /// Microsoft before the input is valid.
    /// </summary>
    /// <response code="200">Started. Body: <c>signInId</c>, <c>userCode</c>, <c>verificationUri</c>, <c>expiresUtc</c>,
    /// <c>intervalSeconds</c>. The user types the code on that page; the caller then calls complete at most once per interval.</response>
    /// <response code="400">The input is invalid (problem details with the field errors), the JSON body is empty, or the name is empty
    /// after cleaning (empty body); Microsoft is not asked.</response>
    /// <response code="409">The Microsoft sign-in is not configured (no valid client id); nothing was sent to Microsoft.</response>
    /// <response code="422">A mailbox with this address already has an account (any kind, same mail server); nothing was sent to Microsoft.</response>
    /// <response code="429">Three sign-ins are already waiting; retry after one ended or expired (at most 15 minutes).</response>
    /// <response code="412">Microsoft rejected the configured application (wrong client id or app registration); nothing was started.</response>
    /// <response code="502">Microsoft refused the request for another reason or could not be reached.</response>
    /// <response code="415">The request has no JSON content type.</response>
    [HttpPost]
    public Task<IActionResult> Start([FromBody] MicrosoftSignInInput input, CancellationToken cancellationToken) =>
        StartAsync(new StartMicrosoftSignInCommand(input, null), true, cancellationToken);

    /// <summary>
    /// Starts a new sign-in for an existing Microsoft account (after it needs a new sign-in). No body. Name and mailbox address are
    /// taken from the account; its message references and notes stay.
    /// </summary>
    /// <response code="200">Started. Same body as for a new account.</response>
    /// <response code="400">The account is not a Microsoft account.</response>
    /// <response code="404">No account has this id (also when the id is not a guid).</response>
    /// <response code="409">The Microsoft sign-in is not configured (no valid client id).</response>
    /// <response code="429">Three sign-ins are already waiting.</response>
    /// <response code="412">Microsoft rejected the configured application (wrong client id or app registration); nothing was started.</response>
    /// <response code="502">Microsoft refused the request for another reason or could not be reached.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("accounts/{accountId:guid}")]
    public Task<IActionResult> Renew(Guid accountId, CancellationToken cancellationToken) =>
        StartAsync(new StartMicrosoftSignInCommand(null, accountId), false, cancellationToken);

    /// <summary>
    /// Starts the sign-in that sets up the open links in Outlook for an existing Microsoft mailbox: a device code for the delegated
    /// Graph permission <c>Mail.ReadBasic</c> only. No body. The mailbox is not signed in again and keeps being read. Complete it with
    /// the complete route; it stores nothing before the new sign-in has proven that it serves this mailbox.
    /// </summary>
    /// <response code="200">Started. Same body as for a new account.</response>
    /// <response code="400">The account is not a Microsoft account.</response>
    /// <response code="404">No account has this id (also when the id is not a guid).</response>
    /// <response code="409">The Microsoft sign-in is not configured (no valid client id).</response>
    /// <response code="412">Microsoft rejected the configured application (wrong client id or app registration); nothing was started.</response>
    /// <response code="424">The mailbox needs a new Microsoft sign-in first ("Neu anmelden"); nothing was sent to Microsoft.</response>
    /// <response code="429">Three sign-ins are already waiting.</response>
    /// <response code="502">Microsoft refused the request for another reason or could not be reached.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("accounts/{accountId:guid}/open-links")]
    public Task<IActionResult> StartOpenLinks(Guid accountId, CancellationToken cancellationToken) =>
        StartAsync(new StartMicrosoftSignInCommand(null, accountId, MicrosoftSignInPurpose.OpenLinks), false, cancellationToken);

    /// <summary>
    /// Asks Microsoft once whether the user finished the sign-in. A call before the interval has passed is answered 202 without
    /// asking Microsoft. After tokens were issued the new access token is tried once at the Microsoft mail server (read-only); a
    /// rejected login saves and creates nothing, any other failure of that check saves the sign-in and reports it unverified.
    /// </summary>
    /// <response code="200">The sign-in of an existing account was renewed, or its open links were set up. Body: <c>accountId</c>,
    /// <c>renewed</c> (true), <c>mailboxVerified</c> (false when the mail server could not be checked and the sign-in was saved
    /// unchecked; always true for open links), <c>openLinksEnabled</c> (true only when the sign-in set up the open links).</response>
    /// <response code="201">A new account was created. Same body, <c>renewed</c> is false.</response>
    /// <response code="202">Still waiting (the user has not finished, the interval has not passed, or Microsoft did not give a usable
    /// answer); empty body. The sign-in stays alive; call again after the interval.</response>
    /// <response code="404">Unknown sign-in id, or one that already ended (it can be completed once), or the account to renew was
    /// deleted meanwhile.</response>
    /// <response code="409">The user declined the sign-in on Microsoft's page. It ended; start again.</response>
    /// <response code="410">The code expired. It ended; start again.</response>
    /// <response code="422">A new account was refused because an account for this mailbox exists already (another sign-in finished
    /// first). The sign-in ended; nothing was saved. Empty body. Or, for an open-link sign-in, body <c>{ "kind": "OpenLinksNotVerified" }</c>:
    /// the new sign-in could not be proven to serve this mailbox (no IMAP token from it, or the mail server could not be checked);
    /// it ended and nothing changed.</response>
    /// <response code="424">Microsoft's sign-in worked but the mailbox refused the login with it: the wrong Microsoft account was
    /// signed in, or IMAP is switched off for the mailbox. The sign-in ended; nothing was saved or changed.</response>
    /// <response code="412">Microsoft rejected the configured application (wrong client id or app registration). It ended;
    /// nothing was saved.</response>
    /// <response code="502">Microsoft reported a final failure for the sign-in (not a transient outage, which stays 202). It ended.</response>
    [HttpPost("{signInId:guid}/complete")]
    public async Task<IActionResult> Complete(Guid signInId, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new CompleteMicrosoftSignInCommand(signInId), cancellationToken);
        if (outcome.Result != CompleteMicrosoftSignInResult.Completed || !outcome.Renewed)
        {
            recorder.MicrosoftCompleted(signInId, outcome.Result);
        }

        return outcome.Result switch
        {
            CompleteMicrosoftSignInResult.Completed => Completed(outcome),
            CompleteMicrosoftSignInResult.Pending => StatusCode(StatusCodes.Status202Accepted),
            CompleteMicrosoftSignInResult.Declined => Conflict(),
            CompleteMicrosoftSignInResult.Expired => StatusCode(StatusCodes.Status410Gone),
            CompleteMicrosoftSignInResult.UnknownSignIn or CompleteMicrosoftSignInResult.UnknownAccount => NotFound(),
            CompleteMicrosoftSignInResult.AccountAlreadyExists => UnprocessableEntity(),
            CompleteMicrosoftSignInResult.MailboxRefusedLogin => StatusCode(StatusCodes.Status424FailedDependency),
            CompleteMicrosoftSignInResult.Failed => StatusCode(StatusCodes.Status502BadGateway),
            CompleteMicrosoftSignInResult.ClientRejected => StatusCode(StatusCodes.Status412PreconditionFailed),
            CompleteMicrosoftSignInResult.OpenLinksNotVerified => UnprocessableEntity(new MicrosoftSignInRefused(outcome.Result)),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null),
        };
    }

    private async Task<IActionResult> StartAsync(StartMicrosoftSignInCommand command, bool fromAddDialog, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(command, cancellationToken);
        if (fromAddDialog)
        {
            recorder.MicrosoftStarted(outcome.Result, outcome.Started?.SignInId);
        }

        return outcome.Result switch
        {
            StartMicrosoftSignInResult.Started => Ok(outcome.Started),
            StartMicrosoftSignInResult.NotConfigured => Conflict(),
            StartMicrosoftSignInResult.TooManyPending => StatusCode(StatusCodes.Status429TooManyRequests),
            StartMicrosoftSignInResult.UnknownAccount => NotFound(),
            StartMicrosoftSignInResult.NotMicrosoftAccount => BadRequest(),
            StartMicrosoftSignInResult.AccountAlreadyExists => UnprocessableEntity(),
            StartMicrosoftSignInResult.MicrosoftUnavailable => StatusCode(StatusCodes.Status502BadGateway),
            StartMicrosoftSignInResult.ClientRejected => StatusCode(StatusCodes.Status412PreconditionFailed),
            StartMicrosoftSignInResult.InvalidName => BadRequest(),
            StartMicrosoftSignInResult.MailboxNeedsSignIn => StatusCode(StatusCodes.Status424FailedDependency),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, null),
        };
    }

    private ObjectResult Completed(CompleteMicrosoftSignInOutcome outcome)
    {
        var body = new MicrosoftSignInCompleted(outcome.AccountId!.Value, outcome.Renewed, outcome.MailboxVerified, outcome.OpenLinksEnabled);
        return StatusCode(outcome.Renewed ? StatusCodes.Status200OK : StatusCodes.Status201Created, body);
    }
}
