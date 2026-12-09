// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The run of a setup playbook, which follows the channel setup guide: <c>GET run</c> answers the run in the asked language (204
/// without a run), <c>POST run</c> starts the default playbook of a kind and replaces a run that exists, except a run of the same kind that awaits
/// the check of a mailbox saved in it, which is kept (400 for a value that is not exactly the name of a kind), <c>DELETE run</c> ends it (204, also without a run), <c>POST run/provider</c> picks a provider playbook
/// that is offered (409 without a run, 400 for any other key, also for a provider that is not offered at this place of the run). The run lives in memory, belongs to the one owner and holds no address,
/// no host the owner typed and no credential, so nothing is loaded or saved here. The writes need the owner session and the request
/// guard header like every write. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is 413. <c>GET fallback-uses</c> lists
/// how often the free AI was used during a playbook, per kind of channel, playbook, error and reason, without any content.
/// </summary>
/// <param name="store">Holds the run</param>
/// <param name="reader">Reads the run in one language</param>
/// <param name="catalogue">The shipped playbooks</param>
/// <param name="mediator">Reads the counter of fallback uses</param>
[ApiController]
[Route("api/setup-playbook")]
[RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
public sealed class SetupPlaybookController(
    SetupPlaybookRunStore store, SetupPlaybookRunReader reader, SetupPlaybookCatalogue catalogue, IMediator mediator) : ControllerBase
{
    [HttpGet("fallback-uses")]
    public Task<IReadOnlyList<SetupFallbackUseView>> FallbackUses(CancellationToken cancellationToken) =>
        mediator.Send(new ListSetupFallbackUsesQuery(), cancellationToken);

    [HttpGet("run")]
    public IActionResult Get([FromQuery] string? language) =>
        reader.Read(language) is { } view ? Ok(view) : NoContent();

    [HttpPost("run")]
    public IActionResult Start([FromBody] StartSetupPlaybookInput input, [FromQuery] string? language)
    {
        if (!SourceKindNames.TryParseExact(input.Kind, out var kind))
        {
            return BadRequest();
        }

        store.Start(new SetupPlaybookRun(catalogue.DefaultOf(kind)));
        return Ok(reader.Read(language));
    }

    [HttpDelete("run")]
    public IActionResult End()
    {
        store.End();
        return NoContent();
    }

    [HttpPost("run/provider")]
    public IActionResult Pick([FromBody] PickSetupProviderInput input)
    {
        var status = store.Decide(run =>
        {
            if (run is null)
            {
                return StatusCodes.Status409Conflict;
            }

            var picked = catalogue.OfferedTo(run).FirstOrDefault(playbook => playbook.Key == input.Key);
            if (picked is null)
            {
                return StatusCodes.Status400BadRequest;
            }

            run.SwitchTo(picked);
            return StatusCodes.Status204NoContent;
        });
        return StatusCode(status);
    }
}
