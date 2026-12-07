// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Drops one chosen kind for good (no reminder names it again); a kind that was never chosen is answered as not chosen.
/// </summary>
/// <param name="guides">Marks the choice as skipped</param>
/// <param name="clock">The time of the skip</param>
public sealed class SkipChannelCommandHandler(IChannelSetupRepository guides, IDistillClock clock)
    : IRequestHandler<SkipChannelCommand, ChannelSetupWriteResult>
{
    public async Task<ChannelSetupWriteResult> Handle(SkipChannelCommand request, CancellationToken cancellationToken) =>
        await guides.SkipAsync(request.Kind, clock.UtcNow, cancellationToken)
            ? ChannelSetupWriteResult.Done
            : ChannelSetupWriteResult.NotChosen;
}
