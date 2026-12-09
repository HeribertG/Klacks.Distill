// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Claims the guide's one self-opening (design E3): only when a default model exists, no source account exists, and the guide never
/// opened itself and was never started. At a start of Distill it may instead claim the guide's one comeback: a guide that opened itself
/// and was closed without an answer (the X, "Später", or a page left while it was open) opens once more (owner decision 2026-12-09).
/// Both claims are atomic, so of two tabs or devices only one opens the guide.
/// </summary>
/// <param name="guides">Claims the self-opening</param>
/// <param name="sources">Tells whether an account exists</param>
/// <param name="llmSettings">Tells whether a default model exists</param>
/// <param name="overview">Builds the overview of a claimed guide</param>
/// <param name="clock">The time of the claim</param>
public sealed class ClaimChannelSetupAutoOpenCommandHandler(
    IChannelSetupRepository guides,
    ISourceAccountRepository sources,
    ILlmSettingsRepository llmSettings,
    IChannelSetupOverviewReader overview,
    IDistillClock clock) : IRequestHandler<ClaimChannelSetupAutoOpenCommand, ChannelSetupAutoOpenAnswer>
{
    private static readonly ChannelSetupAutoOpenAnswer NotClaimed = new(false, null);

    public async Task<ChannelSetupAutoOpenAnswer> Handle(ClaimChannelSetupAutoOpenCommand request, CancellationToken cancellationToken)
    {
        if (await llmSettings.FindDefaultModelAsync(cancellationToken) is null
            || (await sources.ListKindStatsAsync(cancellationToken)).Count > 0
            || !(await guides.TryClaimAutoOpenAsync(clock.UtcNow, cancellationToken)
                || (request.AtStart && await guides.TryClaimComebackAsync(clock.UtcNow, cancellationToken))))
        {
            return NotClaimed;
        }

        return new ChannelSetupAutoOpenAnswer(true, await overview.ReadAsync(cancellationToken));
    }
}
