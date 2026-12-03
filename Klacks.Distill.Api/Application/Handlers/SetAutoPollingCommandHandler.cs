// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes only the owner's switch for automatic reading; the interval, language and budget stay as stored (or unstored). The time of
/// the change is the UTC system time.
/// </summary>
/// <param name="repository">Writes the single settings row</param>
/// <param name="schedule">Gives the switch before the change</param>
/// <param name="time">Names the time of the change</param>
public sealed class SetAutoPollingCommandHandler(IDistillSettingsRepository repository, IPollingScheduleProvider schedule, TimeProvider time)
    : IRequestHandler<SetAutoPollingCommand, bool>
{
    public async Task<bool> Handle(SetAutoPollingCommand request, CancellationToken cancellationToken)
    {
        var before = (await schedule.GetAsync(cancellationToken)).AutoPollingEnabled;
        await repository.SaveAutoPollingAsync(request.AutoPollingEnabled, time.GetUtcNow().UtcDateTime, cancellationToken);
        return before;
    }
}
