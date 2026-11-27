// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Message references the pipeline gave up on and the ones it stored as bulk mail, both with an optional text search.
/// </summary>
/// <param name="mediator">Dispatches queries</param>
[ApiController]
[Route("api/messages")]
public sealed class MessagesController(IMediator mediator) : ControllerBase
{
    [HttpGet("bulk")]
    public Task<PagedList<BulkMessageItem>> ListBulk([FromQuery] BulkListFilter filter, CancellationToken cancellationToken) =>
        mediator.Send(new ListBulkMessagesQuery(filter), cancellationToken);

    [HttpGet("failed")]
    public Task<PagedList<FailedMessageItem>> ListFailed([FromQuery] FailedListFilter filter, CancellationToken cancellationToken) =>
        mediator.Send(new ListFailedMessagesQuery(filter), cancellationToken);
}
