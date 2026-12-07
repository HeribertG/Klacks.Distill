// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Closes the guide with "later": the open kinds stay, and the next full greeting reminds of them.
/// </summary>
/// <param name="guides">Stores the state</param>
/// <param name="clock">The time of the change</param>
public sealed class PostponeChannelSetupCommandHandler(IChannelSetupRepository guides, IDistillClock clock)
    : IRequestHandler<PostponeChannelSetupCommand, ChannelSetupWriteResult>
{
    public async Task<ChannelSetupWriteResult> Handle(PostponeChannelSetupCommand request, CancellationToken cancellationToken)
    {
        await guides.SetStateAsync(ChannelSetupState.Postponed, clock.UtcNow, cancellationToken);
        return ChannelSetupWriteResult.Done;
    }
}
