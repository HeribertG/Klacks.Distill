// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Whether the WhatsApp and Signal helpers are installed and verified (design 8.1): 200 with one entry per network. Needs the owner
/// session like every route. <c>POST signal/install</c> installs the Signal helper of the built-in pin from its GitHub release (needs an
/// unrestricted session and the request guard header like every write; the request carries nothing).
/// </summary>
/// <param name="mediator">Dispatches the query and the command</param>
[ApiController]
[Route("api/linked-device-helpers")]
public sealed class LinkedDeviceHelpersController(IMediator mediator) : ControllerBase
{
    /// <response code="200">One entry per network: <c>network</c>, <c>available</c>, <c>reason</c>, <c>helperVersion</c>,
    /// <c>builtUtc</c>, <c>ageDays</c>, <c>ageWarning</c>, <c>installable</c>, <c>updateAvailable</c>.</response>
    [HttpGet]
    public Task<IReadOnlyList<LinkedDeviceHelperInfo>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListLinkedDeviceHelpersQuery(), cancellationToken);

    /// <response code="200"><c>{ outcome }</c>: Installed, AlreadyInstalled, NotPublished, DownloadFailed, CheckFailed, Unsupported,
    /// CustomPath or WriteFailed.</response>
    /// <response code="409"><c>{ outcome: Busy }</c>: another install runs.</response>
    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPost("signal/install")]
    public async Task<IActionResult> InstallSignal(CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new InstallSignalHelperCommand(), cancellationToken);
        var answer = new SignalHelperInstallAnswer(outcome);
        return outcome == SignalHelperInstallOutcome.Busy ? Conflict(answer) : Ok(answer);
    }
}
