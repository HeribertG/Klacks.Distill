// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the effective settings and the tokens used today.
/// </summary>
/// <param name="settings">Effective note language and budget</param>
/// <param name="usage">Token counter of the day</param>
/// <param name="clock">Names today</param>
public sealed class GetDistillSettingsQueryHandler(IDistillSettingsProvider settings, ILlmUsageRepository usage, IDistillClock clock)
    : IRequestHandler<GetDistillSettingsQuery, DistillSettingsSummary>
{
    public async Task<DistillSettingsSummary> Handle(GetDistillSettingsQuery request, CancellationToken cancellationToken)
    {
        var effective = await settings.GetAsync(cancellationToken);
        var used = await usage.GetTotalTokensAsync(clock.Today, cancellationToken);
        return new DistillSettingsSummary(effective.NoteLanguage, effective.DailyTokenBudget, used, effective.AssistantPseudonymize);
    }
}
