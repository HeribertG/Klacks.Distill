// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Message references the pipeline gave up on and the ones it stored as bulk mail.
/// </summary>
/// <param name="mediator">Dispatches queries</param>
[ApiController]
[Route("api/messages")]
public sealed class MessagesController(IMediator mediator) : ControllerBase
{
    [HttpGet("bulk")]
    public Task<List<BulkMessageItem>> ListBulk(CancellationToken cancellationToken) =>
        mediator.Send(new ListBulkMessagesQuery(), cancellationToken);

    [HttpGet("failed")]
    public Task<List<FailedMessageItem>> ListFailed(CancellationToken cancellationToken) =>
        mediator.Send(new ListFailedMessagesQuery(), cancellationToken);
}
