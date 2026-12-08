// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Proposes the server for a mail address; POST so the address stays out of URLs and request logs. Answers 400 for an address that
/// is not a plain address with a valid domain. Sends nothing anywhere.
/// </summary>
/// <param name="mediator">Dispatches the query</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/mailbox-settings")]
public sealed class MailboxSettingsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    [HttpPost("proposal")]
    public async Task<ActionResult<MailboxProposal>> Propose([FromBody] MailboxProposalInput input, CancellationToken cancellationToken)
    {
        var proposal = await mediator.Send(new ProposeMailboxSettingsQuery(input.Address), cancellationToken);
        if (proposal is null)
        {
            return BadRequest();
        }

        recorder.ProviderRecognised(proposal);
        return Ok(proposal);
    }
}
