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
/// Discourse forums: start the device authorisation for a new forum or for the renewal of a stored key, poll it, cancel it. The
/// browser never sees the device code, the nonce or the key; it holds an opaque attempt id, the user code and the activation link
/// that Distill built on the forum host the owner typed. Nothing is sent to a forum before the body is valid and the forum is an
/// acceptable public host. Error bodies carry no text of a forum: the 424 body is one fixed word. Deleting, listing and testing use
/// the source-account routes. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read; a
/// Retry-After is at most <see cref="SecretRequestLimits.MaxRetryAfterSeconds"/> seconds.
/// </summary>
/// <param name="mediator">Dispatches the commands</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/discourse-accounts")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class DiscourseAccountsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    /// <response code="201">Started. Body: <c>authorisationId</c>, <c>userCode</c>, <c>activationUrl</c>, <c>expiresInSeconds</c>, <c>pollIntervalSeconds</c>.</response>
    /// <response code="400">Malformed body, a forum that is not an acceptable public host, or a given name that is empty after cleaning; nothing was sent.</response>
    /// <response code="409">Three authorisations are already pending.</response>
    /// <response code="424">Body <c>{ reason }</c>: <c>notDiscourse</c>, <c>noDeviceCode</c> or <c>readScopeNotAllowed</c>.</response>
    /// <response code="429">The forum rate-limited the request; header <c>Retry-After</c>.</response>
    /// <response code="502">The forum could not be reached or answered with an error, a redirect or something that is not JSON.</response>
    [HttpPost("authorisations")]
    public async Task<IActionResult> Start([FromBody] DiscourseForumInput input, CancellationToken cancellationToken) =>
        Answer(await mediator.Send(new StartDiscourseAuthorisationCommand(input), cancellationToken));

    /// <response code="201">Started, as for a new forum; the stored host and client id are used.</response>
    /// <response code="400">The stored host is no longer an acceptable public host; nothing was sent.</response>
    /// <response code="404">No account has this id.</response>
    /// <response code="409">The account is not a Discourse account, or three authorisations are already pending.</response>
    /// <response code="424">Body <c>{ reason }</c>.</response>
    /// <response code="429">The forum rate-limited the request; header <c>Retry-After</c>.</response>
    /// <response code="502">The forum could not be reached or is not usable.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("{accountId:guid}/authorisations")]
    public async Task<IActionResult> Renew(Guid accountId, CancellationToken cancellationToken) =>
        Answer(await mediator.Send(new StartDiscourseRenewalCommand(accountId), cancellationToken));

    /// <response code="200">Body <c>{ state }</c> with <c>pending</c>, <c>created</c>, <c>renewed</c>, <c>denied</c>, <c>expired</c>, <c>alreadyExists</c>, <c>wrongAccount</c>, <c>scopeNotAllowed</c>, <c>rateLimited</c> or <c>failed</c>, plus the members that state names.</response>
    /// <response code="404">The attempt is unknown or already ended.</response>
    [HttpPost("authorisations/{attemptId:guid}/poll")]
    public async Task<IActionResult> Poll(Guid attemptId, CancellationToken cancellationToken)
    {
        var status = await mediator.Send(new PollDiscourseAuthorisationCommand(attemptId), cancellationToken);
        if (status is null)
        {
            return NotFound();
        }

        if (status.State == DiscourseWireWords.StateCreated)
        {
            recorder.AccountSaved(SourceKind.Discourse);
        }

        return Ok(status);
    }

    /// <response code="204">Cancelled, also when the attempt is unknown.</response>
    [HttpDelete("authorisations/{attemptId:guid}")]
    public async Task<IActionResult> Cancel(Guid attemptId, CancellationToken cancellationToken)
    {
        await mediator.Send(new CancelDiscourseAuthorisationCommand(attemptId), cancellationToken);
        return NoContent();
    }

    private IActionResult Answer(DiscourseAuthorisationStart start) => start.Result switch
    {
        StartDiscourseAuthorisationResult.Started => StatusCode(
            StatusCodes.Status201Created,
            new DiscourseAuthorisationStarted(
                start.AttemptId!.Value, start.UserCode!, start.ActivationUrl!, start.ExpiresInSeconds, start.PollIntervalSeconds)),
        StartDiscourseAuthorisationResult.InvalidForum or StartDiscourseAuthorisationResult.InvalidName => BadRequest(),
        StartDiscourseAuthorisationResult.NotDiscourse
            or StartDiscourseAuthorisationResult.NoDeviceCode
            or StartDiscourseAuthorisationResult.ScopeNotAllowed => StatusCode(
                StatusCodes.Status424FailedDependency, new { reason = DiscourseWireWords.ReasonOf(start.Result) }),
        StartDiscourseAuthorisationResult.TooManyPending or StartDiscourseAuthorisationResult.NotDiscourseAccount => Conflict(),
        StartDiscourseAuthorisationResult.UnknownAccount => NotFound(),
        StartDiscourseAuthorisationResult.RateLimited => TooManyRequests(start.RetryAfterSeconds),
        StartDiscourseAuthorisationResult.ServerUnavailable => StatusCode(StatusCodes.Status502BadGateway),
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
