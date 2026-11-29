// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Whether the WhatsApp and Signal helpers are installed and verified (design 8.1): 200 with one entry per network. Needs the owner
/// session like every route.
/// </summary>
/// <param name="mediator">Dispatches the query</param>
[ApiController]
[Route("api/linked-device-helpers")]
public sealed class LinkedDeviceHelpersController(IMediator mediator) : ControllerBase
{
    /// <response code="200">One entry per network: <c>network</c>, <c>available</c>, <c>reason</c>, <c>helperVersion</c>,
    /// <c>builtUtc</c>, <c>ageDays</c>, <c>ageWarning</c>.</response>
    [HttpGet]
    public Task<IReadOnlyList<LinkedDeviceHelperInfo>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListLinkedDeviceHelpersQuery(), cancellationToken);
}
