// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes only the minutes between two automatic passes; the switch, language and budget stay as stored (or unstored). An interval
/// outside the polling limits is refused with an exception, nothing is written then. The time of the change is the UTC system time.
/// </summary>
/// <param name="repository">Writes the single settings row</param>
/// <param name="schedule">Gives the effective interval before the change</param>
/// <param name="time">Names the time of the change</param>
public sealed class SetPollIntervalCommandHandler(IDistillSettingsRepository repository, IPollingScheduleProvider schedule, TimeProvider time)
    : IRequestHandler<SetPollIntervalCommand, int>
{
    public async Task<int> Handle(SetPollIntervalCommand request, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(request.PollIntervalMinutes, DistillSettingLimits.MinPollIntervalMinutes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.PollIntervalMinutes, DistillSettingLimits.MaxPollIntervalMinutes);
        var before = (await schedule.GetAsync(cancellationToken)).PollIntervalMinutes;
        await repository.SavePollIntervalAsync(request.PollIntervalMinutes, time.GetUtcNow().UtcDateTime, cancellationToken);
        return before;
    }
}
