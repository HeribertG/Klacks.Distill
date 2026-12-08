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
/// Mastodon accounts: create one from the instance and a pasted access token, and renew its token. The token is accepted, never
/// returned, and nothing is sent to the instance before the body is valid (16 to 200 visible ASCII characters) and the instance is
/// an acceptable public host. Error bodies carry no text of the instance; only a 412 names scopes, from Distill's own fixed
/// vocabulary. Deleting, listing and testing use the source-account routes. A body over
/// <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read; a Retry-After is at most
/// <see cref="SecretRequestLimits.MaxRetryAfterSeconds"/> seconds.
/// </summary>
/// <param name="mediator">Dispatches the commands</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/mastodon-accounts")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class MastodonAccountsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    /// <response code="201">Created. Body: <c>accountId</c>, <c>instanceHost</c>, <c>acct</c>, <c>scopesProven</c> (false: Distill never writes, but could not prove that the token is read-only).</response>
    /// <response code="400">Malformed body, a token of the wrong shape, an instance that is not an acceptable public host, or a given name that is empty after cleaning; nothing was sent to the instance.</response>
    /// <response code="412">The token lacks a scope or its application can write. Body: <c>missingScopes</c>, <c>writableScopes</c>. Nothing was saved.</response>
    /// <response code="422">This instance and account already have an account.</response>
    /// <response code="424">The instance refused the token.</response>
    /// <response code="429">The instance rate-limited the check; header <c>Retry-After</c>.</response>
    /// <response code="502">The instance could not be reached or answered with an error, a redirect or something that is not JSON.</response>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] MastodonAccountInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new CreateMastodonAccountCommand(input), cancellationToken);
        if (outcome.Result == CreateMastodonAccountResult.Created)
        {
            recorder.AccountSaved(SourceKind.Mastodon);
        }

        return outcome.Result switch
        {
            CreateMastodonAccountResult.Created => StatusCode(StatusCodes.Status201Created, outcome.Created),
            CreateMastodonAccountResult.InvalidInstance or CreateMastodonAccountResult.InvalidName => BadRequest(),
            CreateMastodonAccountResult.TokenRefused => StatusCode(StatusCodes.Status424FailedDependency),
            CreateMastodonAccountResult.ScopeProblem => StatusCode(StatusCodes.Status412PreconditionFailed, outcome.ScopeProblem),
            CreateMastodonAccountResult.AlreadyExists => UnprocessableEntity(),
            CreateMastodonAccountResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
            CreateMastodonAccountResult.ServerUnavailable => StatusCode(StatusCodes.Status502BadGateway),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    /// <response code="204">Renewed: flag and last error cleared, cursors and notes kept.</response>
    /// <response code="400">Malformed body or a token of the wrong shape.</response>
    /// <response code="404">No account has this id.</response>
    /// <response code="409">The account is not a Mastodon account.</response>
    /// <response code="412">The token lacks a scope or its application can write. Body: <c>missingScopes</c>, <c>writableScopes</c>.</response>
    /// <response code="422">The token belongs to another account or instance; nothing changed.</response>
    /// <response code="424">The instance refused the token.</response>
    /// <response code="429">The instance rate-limited the check; header <c>Retry-After</c>.</response>
    /// <response code="502">The instance could not be reached or answered with an error, a redirect or something that is not JSON.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("{id:guid}/token")]
    public async Task<IActionResult> RenewToken(Guid id, [FromBody] MastodonTokenInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new RenewMastodonTokenCommand(id, input.AccessToken), cancellationToken);
        return outcome.Result switch
        {
            RenewMastodonTokenResult.Renewed => NoContent(),
            RenewMastodonTokenResult.UnknownAccount => NotFound(),
            RenewMastodonTokenResult.NotMastodonAccount => Conflict(),
            RenewMastodonTokenResult.ScopeProblem => StatusCode(StatusCodes.Status412PreconditionFailed, outcome.ScopeProblem),
            RenewMastodonTokenResult.WrongAccount => UnprocessableEntity(),
            RenewMastodonTokenResult.TokenRefused => StatusCode(StatusCodes.Status424FailedDependency),
            RenewMastodonTokenResult.RateLimited => TooManyRequests(outcome.RetryAfterSeconds),
            RenewMastodonTokenResult.ServerUnavailable => StatusCode(StatusCodes.Status502BadGateway),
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
