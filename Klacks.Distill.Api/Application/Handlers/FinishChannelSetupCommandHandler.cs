// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Ends the guide: no reminder follows until the owner starts it again.
/// </summary>
/// <param name="guides">Stores the state</param>
/// <param name="clock">The time of the change</param>
public sealed class FinishChannelSetupCommandHandler(IChannelSetupRepository guides, IDistillClock clock)
    : IRequestHandler<FinishChannelSetupCommand, ChannelSetupWriteResult>
{
    public async Task<ChannelSetupWriteResult> Handle(FinishChannelSetupCommand request, CancellationToken cancellationToken)
    {
        await guides.SetStateAsync(ChannelSetupState.Finished, clock.UtcNow, cancellationToken);
        return ChannelSetupWriteResult.Done;
    }
}
