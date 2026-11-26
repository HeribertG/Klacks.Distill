// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Source accounts: create and list. Secrets are accepted on create and never returned.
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
}
