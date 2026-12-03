// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Merges the stored schedule over the configuration: the stored interval wins, else the configured one; both are kept inside the limits.
/// </summary>
/// <param name="repository">Reads the stored settings row</param>
/// <param name="options">Configured interval and the operator kill switch</param>
public sealed class PollingScheduleProvider(IDistillSettingsRepository repository, IOptions<DistillOptions> options) : IPollingScheduleProvider
{
    public async Task<EffectivePollingSchedule> GetAsync(CancellationToken cancellationToken)
    {
        var stored = await repository.FindAsync(cancellationToken);
        var interval = Math.Clamp(
            stored?.PollIntervalMinutes ?? options.Value.PollIntervalMinutes,
            DistillSettingLimits.MinPollIntervalMinutes,
            DistillSettingLimits.MaxPollIntervalMinutes);
        return new EffectivePollingSchedule(stored?.AutoPollingEnabled ?? true, interval, !options.Value.PollingEnabled);
    }
}
