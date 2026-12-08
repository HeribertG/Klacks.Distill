// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Commands;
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
/// Slack accounts: create one from a pasted user token and renew its token. The token is accepted, never returned, and nothing is sent
/// to Slack before the body is valid (a user token of visible ASCII characters starting with <c>xoxp-</c>, at most 800 characters).
/// Error bodies carry no Slack text; only a 412 names the missing scopes. Deleting, listing and testing use the source-account routes.
/// A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read; a Retry-After is at most
/// <see cref="SecretRequestLimits.MaxRetryAfterSeconds"/> seconds.
/// </summary>
/// <param name="mediator">Dispatches the commands</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/slack-accounts")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class SlackAccountsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    /// <response code="201">Created. Body: <c>accountId</c>, <c>workspaceName</c>, <c>workspaceDomain</c>, <c>slackUserName</c>.</response>
    /// <response code="400">Malformed body, not a user token, or a given name that is empty after cleaning; nothing was sent to Slack.</response>
    /// <response code="412">The token works but lacks scopes. Body: <c>missingScopes</c>. Nothing was saved.</response>
    /// <response code="422">This workspace and Slack user already have an account.</response>
    /// <response code="424">Slack refused the token.</response>
    /// <response code="429">Slack rate-limited the check; header <c>Retry-After</c>.</response>
    /// <response code="502">Slack could not be reached or answered with another error.</response>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SlackAccountInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new CreateSlackAccountCommand(input), cancellationToken);
        if (outcome.Result == CreateSlackAccountResult.Created)
        {
            recorder.AccountSaved(SourceKind.Slack);
        }

        return outcome.Result switch
        {
            CreateSlackAccountResult.Created => StatusCode(StatusCodes.Status201Created, outcome.Created),
            CreateSlackAccountResult.TokenRefused => StatusCode(StatusCodes.Status424FailedDependency),
            CreateSlackAccountResult.MissingScopes => StatusCode(StatusCodes.Status412PreconditionFailed, new SlackMissingScopes(outcome.MissingScopes)),
            CreateSlackAccountResult.AlreadyExists => UnprocessableEntity(),
            CreateSlackAccountResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
            CreateSlackAccountResult.SlackUnavailable => StatusCode(StatusCodes.Status502BadGateway),
            CreateSlackAccountResult.InvalidName => BadRequest(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    /// <response code="204">Renewed: flag and last error cleared, cursors and notes kept.</response>
    /// <response code="400">Malformed body or not a user token.</response>
    /// <response code="404">No account has this id.</response>
    /// <response code="409">The account is not a Slack account.</response>
    /// <response code="412">The token lacks scopes. Body: <c>missingScopes</c>.</response>
    /// <response code="422">The token belongs to another workspace or Slack user; nothing changed.</response>
    /// <response code="424">Slack refused the token.</response>
    /// <response code="429">Slack rate-limited the check; header <c>Retry-After</c>.</response>
    /// <response code="502">Slack could not be reached or answered with another error.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("{id:guid}/token")]
    public async Task<IActionResult> RenewToken(Guid id, [FromBody] SlackTokenInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new RenewSlackTokenCommand(id, input.UserToken), cancellationToken);
        return outcome.Result switch
        {
            RenewSlackTokenResult.Renewed => NoContent(),
            RenewSlackTokenResult.UnknownAccount => NotFound(),
            RenewSlackTokenResult.NotSlackAccount => Conflict(),
            RenewSlackTokenResult.MissingScopes => StatusCode(StatusCodes.Status412PreconditionFailed, new SlackMissingScopes(outcome.MissingScopes)),
            RenewSlackTokenResult.WrongAccount => UnprocessableEntity(),
            RenewSlackTokenResult.TokenRefused => StatusCode(StatusCodes.Status424FailedDependency),
            RenewSlackTokenResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
            RenewSlackTokenResult.SlackUnavailable => StatusCode(StatusCodes.Status502BadGateway),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    private StatusCodeResult TooManyRequests(int? retryAfterSeconds)
    {
        if (retryAfterSeconds is { } seconds)
        {
            Response.Headers.RetryAfter = Math.Clamp(seconds, 0, SecretRequestLimits.MaxRetryAfterSeconds).ToString(CultureInfo.InvariantCulture);
        }

        return StatusCode(StatusCodes.Status429TooManyRequests);
    }
}
