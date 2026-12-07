// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The channel setup guide (design 5): <c>GET</c> answers the overview (state, every kind of the channel catalogue with keys, flags and
/// account counts, the open kinds, the display names of the services that come by mail). The writes change only the guide's own state
/// and need the owner session and the request guard header like every write: <c>auto-open</c> claims the one self-opening,
/// <c>choose</c> stores the picked kinds (400 for an empty, unknown, repeated or unavailable kind), <c>skip/{kind}</c> drops one kind
/// (400 for a value that is not exactly the name of a kind, 409 for a kind that is not chosen), <c>postpone</c> and <c>finish</c> set
/// the state. A body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is 413. Nothing here carries a name, host or secret.
/// </summary>
/// <param name="mediator">Dispatches the query and the commands</param>
[ApiController]
[Route("api/channel-setup")]
public sealed class ChannelSetupController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<ChannelSetupOverview> Get(CancellationToken cancellationToken) =>
        mediator.Send(new GetChannelSetupQuery(), cancellationToken);

    [HttpPost("auto-open")]
    public Task<ChannelSetupAutoOpenAnswer> AutoOpen(CancellationToken cancellationToken) =>
        mediator.Send(new ClaimChannelSetupAutoOpenCommand(), cancellationToken);

    [HttpPost("choose")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> Choose([FromBody] ChooseChannelsInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ChooseChannelsCommand(input.Kinds!), cancellationToken);
        return result == ChannelSetupWriteResult.Done
            ? NoContent()
            : Refused(ChannelSetupErrorTexts.KindsKey, ChannelSetupErrorTexts.KindUnavailable);
    }

    [HttpPost("skip/{kind}")]
    public async Task<IActionResult> Skip(string kind, CancellationToken cancellationToken)
    {
        if (!TryParseKind(kind, out var parsed))
        {
            return Refused(ChannelSetupErrorTexts.KindKey, ChannelSetupErrorTexts.KindUnknown);
        }

        var result = await mediator.Send(new SkipChannelCommand(parsed), cancellationToken);
        return result == ChannelSetupWriteResult.Done ? NoContent() : Conflict();
    }

    [HttpPost("postpone")]
    public async Task<IActionResult> Postpone(CancellationToken cancellationToken)
    {
        await mediator.Send(new PostponeChannelSetupCommand(), cancellationToken);
        return NoContent();
    }

    [HttpPost("finish")]
    public async Task<IActionResult> Finish(CancellationToken cancellationToken)
    {
        await mediator.Send(new FinishChannelSetupCommand(), cancellationToken);
        return NoContent();
    }

    private static bool TryParseKind(string value, out SourceKind kind) =>
        Enum.TryParse(value, ignoreCase: false, out kind)
        && Enum.IsDefined(kind)
        && string.Equals(kind.ToString(), value, StringComparison.Ordinal);

    private IActionResult Refused(string key, string text)
    {
        ModelState.AddModelError(key, text);
        return ValidationProblem(ModelState);
    }
}
