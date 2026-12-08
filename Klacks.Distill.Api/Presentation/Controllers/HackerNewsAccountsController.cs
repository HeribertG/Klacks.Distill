// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Hacker News accounts: create one from the user name. There is no secret, so there is no renewal; deleting, listing, the mode and
/// testing use the source-account routes. Nothing is sent to Hacker News before the body is valid. Error bodies carry no text of
/// Hacker News. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read.
/// </summary>
/// <param name="mediator">Dispatches the command</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/hacker-news-accounts")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class HackerNewsAccountsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    /// <response code="201">Created. Body: <c>accountId</c>, <c>userName</c>.</response>
    /// <response code="400">Malformed body, a user name of the wrong shape, or a given name that is empty after cleaning; nothing was sent.</response>
    /// <response code="422">This user name already has an account.</response>
    /// <response code="424">Hacker News does not know this user name, or the user has no public activity yet.</response>
    /// <response code="502">Hacker News could not be reached or answered with an error or something that is not JSON.</response>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] HackerNewsAccountInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new CreateHackerNewsAccountCommand(input), cancellationToken);
        if (outcome.Result == CreateHackerNewsAccountResult.Created)
        {
            recorder.AccountSaved(SourceKind.HackerNews);
        }

        return outcome.Result switch
        {
            CreateHackerNewsAccountResult.Created => StatusCode(StatusCodes.Status201Created, outcome.Created),
            CreateHackerNewsAccountResult.InvalidUserName or CreateHackerNewsAccountResult.InvalidName => BadRequest(),
            CreateHackerNewsAccountResult.UserNotFound => StatusCode(StatusCodes.Status424FailedDependency),
            CreateHackerNewsAccountResult.AlreadyExists => UnprocessableEntity(),
            CreateHackerNewsAccountResult.ServerUnavailable => StatusCode(StatusCodes.Status502BadGateway),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }
}
