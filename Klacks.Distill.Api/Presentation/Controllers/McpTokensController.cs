// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Management of the MCP access for external AI tools: create, list and revoke tokens, read and set the main switch. The owner's
/// session is required; an MCP token is never accepted here. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with
/// 413 before it is read. The token string is in the answer of the create request only. A refusal carries the name of the result and
/// nothing else.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/mcp")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class McpTokensController(IMediator mediator) : ControllerBase
{
    /// <response code="201">Created. Body: the token with its one-time <c>plainKey</c>.</response>
    /// <response code="400"><c>LabelInvalid</c> or <c>AccessModeNotAvailable</c>, or a malformed body.</response>
    /// <response code="409"><c>TooManyTokens</c>: ten tokens are already active; <c>NotAvailableInInternetMode</c>: the installation runs
    /// in the internet mode, where MCP waits for its own sign-in.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPost("tokens")]
    public async Task<IActionResult> CreateToken([FromBody] McpTokenInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new CreateMcpTokenCommand(input), cancellationToken);
        return outcome.Result switch
        {
            CreateMcpTokenResult.Created => StatusCode(StatusCodes.Status201Created, outcome.Created),
            CreateMcpTokenResult.TooManyTokens or CreateMcpTokenResult.NotAvailableInInternetMode => Conflict(Refusal(outcome.Result)),
            _ => BadRequest(Refusal(outcome.Result)),
        };
    }

    [HttpGet("tokens")]
    public Task<List<McpTokenSummary>> ListTokens(CancellationToken cancellationToken) =>
        mediator.Send(new ListMcpTokensQuery(), cancellationToken);

    /// <response code="204">Revoked (also when it was revoked before).</response>
    /// <response code="404">No token has this id.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpDelete("tokens/{id:guid}")]
    public async Task<IActionResult> RevokeToken(Guid id, CancellationToken cancellationToken) =>
        await mediator.Send(new RevokeMcpTokenCommand(id), cancellationToken) ? NoContent() : NotFound();

    [HttpGet("settings")]
    public Task<McpSettingsSummary> GetSettings(CancellationToken cancellationToken) =>
        mediator.Send(new GetMcpSettingsQuery(), cancellationToken);

    /// <response code="204">Stored.</response>
    /// <response code="409"><c>DisabledByConfiguration</c>: the installation's configuration forbids MCP;
    /// <c>NotAvailableInInternetMode</c>:
    /// the installation runs in the internet mode.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.PolicyName)]
    [HttpPut("settings")]
    public async Task<IActionResult> UpdateSettings([FromBody] McpSettingsInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateMcpSettingsCommand(input), cancellationToken);
        return result == UpdateMcpSettingsResult.Updated ? NoContent() : Conflict(Refusal(result));
    }

    private static McpRefusal Refusal<TResult>(TResult result) where TResult : struct, Enum => new(result.ToString());
}
