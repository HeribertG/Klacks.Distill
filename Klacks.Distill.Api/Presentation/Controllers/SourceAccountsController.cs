// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Source accounts: create, list, test the connection and delete. Secrets are accepted on create and never returned.
/// Deleting removes only the own rows of Distill (account, message references, notes); nothing happens on the mail server.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/source-accounts")]
public sealed class SourceAccountsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<List<SourceAccountSummary>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListSourceAccountsQuery(), cancellationToken);

    [HttpPost]
    public Task<Guid> Create([FromBody] SourceAccountInput input, CancellationToken cancellationToken) =>
        mediator.Send(new CreateSourceAccountCommand(input), cancellationToken);

    [HttpPost("{id:guid}/test")]
    public async Task<ActionResult<SourceConnectionTestResult>> TestConnection(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new TestSourceAccountConnectionCommand(id), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var removed = await mediator.Send(new DeleteSourceAccountCommand(id), cancellationToken);
        return removed ? NoContent() : NotFound();
    }
}
