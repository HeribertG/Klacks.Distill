// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the effective briefing settings.
/// </summary>
/// <param name="settings">Merges the stored settings over the defaults</param>
public sealed class GetBriefingSettingsQueryHandler(IDistillSettingsProvider settings) : IRequestHandler<GetBriefingSettingsQuery, BriefingSettingsSummary>
{
    public async Task<BriefingSettingsSummary> Handle(GetBriefingSettingsQuery request, CancellationToken cancellationToken)
    {
        var effective = await settings.GetAsync(cancellationToken);
        return new BriefingSettingsSummary(effective.BriefingSentence, effective.BriefingPauseHours);
    }
}
