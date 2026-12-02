// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the polling columns of the settings row; the timer reads them at its next check.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="clock">Names the time of the change</param>
public sealed class UpdatePollingSettingsCommandHandler(IDistillSettingsRepository repository, IDistillClock clock)
    : IRequestHandler<UpdatePollingSettingsCommand>
{
    public async Task<Unit> Handle(UpdatePollingSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        await repository.SavePollingAsync(input.AutoPollingEnabled!.Value, input.PollIntervalMinutes!.Value, clock.UtcNow, cancellationToken);
        return Unit.Value;
    }
}
