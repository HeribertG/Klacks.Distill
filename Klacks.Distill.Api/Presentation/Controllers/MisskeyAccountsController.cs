// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Misskey servers: start the MiAuth authorisation for a new server or for the renewal of a stored token, poll it, cancel it. The
/// browser never sees the token; it holds an opaque attempt id and the consent address that Distill built on the server host the owner
/// typed (the address holds the MiAuth session and is shown nowhere else). Nothing is sent to a server before the body is valid and
/// the server is an acceptable public host. Error bodies carry no text of a server: the 424 body is one fixed word. Deleting, listing
/// and testing use the source-account routes. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it
/// is read; a Retry-After is at most <see cref="SecretRequestLimits.MaxRetryAfterSeconds"/> seconds.
/// </summary>
/// <param name="mediator">Dispatches the commands</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/misskey-accounts")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class MisskeyAccountsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    /// <response code="201">Started. Body: <c>authorisationId</c>, <c>authorizeUrl</c>, <c>expiresInSeconds</c>, <c>pollIntervalSeconds</c>.</response>
    /// <response code="400">Malformed body, a server that is not an acceptable public host, or a given name that is empty after cleaning; nothing was sent.</response>
    /// <response code="409">Three authorisations are already pending.</response>
    /// <response code="424">Body <c>{ reason }</c>: <c>notMisskey</c> or <c>tooOld</c>.</response>
    /// <response code="429">The server rate-limited the request; header <c>Retry-After</c>.</response>
    /// <response code="502">The server could not be reached or answered with an error, a redirect or something that is not JSON.</response>
    [HttpPost("authorisations")]
    public async Task<IActionResult> Start([FromBody] MisskeyServerInput input, CancellationToken cancellationToken) =>
        Answer(await mediator.Send(new StartMisskeyAuthorisationCommand(input), cancellationToken));

    /// <response code="201">Started, as for a new server; the stored host is used.</response>
    /// <response code="400">The stored host is no longer an acceptable public host; nothing was sent.</response>
    /// <response code="404">No account has this id.</response>
    /// <response code="409">The account is not a Misskey account, or three authorisations are already pending.</response>
    /// <response code="424">Body <c>{ reason }</c>.</response>
    /// <response code="429">The server rate-limited the request; header <c>Retry-After</c>.</response>
    /// <response code="502">The server could not be reached or is not usable.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("{accountId:guid}/authorisations")]
    public async Task<IActionResult> Renew(Guid accountId, CancellationToken cancellationToken) =>
        Answer(await mediator.Send(new StartMisskeyRenewalCommand(accountId), cancellationToken));

    /// <response code="200">Body <c>{ state }</c> with <c>pending</c>, <c>created</c>, <c>renewed</c>, <c>expired</c>, <c>alreadyExists</c>, <c>wrongAccount</c>, <c>missingPermission</c>, <c>rateLimited</c> or <c>failed</c>, plus the members that state names.</response>
    /// <response code="404">The attempt is unknown or already ended.</response>
    [HttpPost("authorisations/{attemptId:guid}/poll")]
    public async Task<IActionResult> Poll(Guid attemptId, CancellationToken cancellationToken)
    {
        var status = await mediator.Send(new PollMisskeyAuthorisationCommand(attemptId), cancellationToken);
        if (status is null)
        {
            return NotFound();
        }

        if (status.State == MisskeyWireWords.StateCreated)
        {
            recorder.AccountSaved(SourceKind.Misskey);
        }

        return Ok(status);
    }

    /// <response code="204">Cancelled, also when the attempt is unknown.</response>
    [HttpDelete("authorisations/{attemptId:guid}")]
    public async Task<IActionResult> Cancel(Guid attemptId, CancellationToken cancellationToken)
    {
        await mediator.Send(new CancelMisskeyAuthorisationCommand(attemptId), cancellationToken);
        return NoContent();
    }

    private IActionResult Answer(MisskeyAuthorisationStart start) => start.Result switch
    {
        StartMisskeyAuthorisationResult.Started => StatusCode(
            StatusCodes.Status201Created,
            new MisskeyAuthorisationStarted(start.AttemptId!.Value, start.AuthorizeUrl!, start.ExpiresInSeconds, start.PollIntervalSeconds)),
        StartMisskeyAuthorisationResult.InvalidServer or StartMisskeyAuthorisationResult.InvalidName => BadRequest(),
        StartMisskeyAuthorisationResult.NotMisskey or StartMisskeyAuthorisationResult.TooOld => StatusCode(
            StatusCodes.Status424FailedDependency, new { reason = MisskeyWireWords.ReasonOf(start.Result) }),
        StartMisskeyAuthorisationResult.TooManyPending or StartMisskeyAuthorisationResult.NotMisskeyAccount => Conflict(),
        StartMisskeyAuthorisationResult.UnknownAccount => NotFound(),
        StartMisskeyAuthorisationResult.RateLimited => TooManyRequests(start.RetryAfterSeconds),
        StartMisskeyAuthorisationResult.ServerUnavailable => StatusCode(StatusCodes.Status502BadGateway),
        _ => throw new ArgumentOutOfRangeException(nameof(start), start.Result, null),
    };

    private StatusCodeResult TooManyRequests(int? retryAfterSeconds)
    {
        if (retryAfterSeconds is { } seconds)
        {
            Response.Headers.RetryAfter = Math.Clamp(seconds, 0, SecretRequestLimits.MaxRetryAfterSeconds).ToString(CultureInfo.InvariantCulture);
        }

        return StatusCode(StatusCodes.Status429TooManyRequests);
    }
}
