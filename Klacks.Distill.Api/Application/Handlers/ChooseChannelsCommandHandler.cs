// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the kinds the owner chose and starts guiding; refuses an empty list, an unknown or repeated kind and a kind that cannot be
/// connected here, and then stores nothing.
/// </summary>
/// <param name="guides">Stores the choice</param>
/// <param name="availability">Whether each kind can be connected here</param>
/// <param name="clock">The time of the choice</param>
public sealed class ChooseChannelsCommandHandler(
    IChannelSetupRepository guides,
    IChannelAvailabilityReader availability,
    IDistillClock clock) : IRequestHandler<ChooseChannelsCommand, ChannelSetupWriteResult>
{
    public async Task<ChannelSetupWriteResult> Handle(ChooseChannelsCommand request, CancellationToken cancellationToken)
    {
        var kinds = request.Kinds;
        if (kinds.Count == 0 || kinds.Distinct().Count() != kinds.Count || !kinds.All(kind => Enum.IsDefined(kind)))
        {
            return ChannelSetupWriteResult.Refused;
        }

        var answers = await availability.ReadAsync(cancellationToken);
        if (!kinds.All(kind => answers.TryGetValue(kind, out var answer) && answer.Available))
        {
            return ChannelSetupWriteResult.Refused;
        }

        await guides.ChooseAsync(kinds, clock.UtcNow, cancellationToken);
        return ChannelSetupWriteResult.Done;
    }
}
