// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the effective polling schedule.
/// </summary>
/// <param name="schedule">Merges the stored schedule over the configuration</param>
public sealed class GetPollingSettingsQueryHandler(IPollingScheduleProvider schedule)
    : IRequestHandler<GetPollingSettingsQuery, PollingSettingsSummary>
{
    public async Task<PollingSettingsSummary> Handle(GetPollingSettingsQuery request, CancellationToken cancellationToken)
    {
        var effective = await schedule.GetAsync(cancellationToken);
        return new PollingSettingsSummary(effective.AutoPollingEnabled, effective.PollIntervalMinutes, effective.DisabledByServer);
    }
}
