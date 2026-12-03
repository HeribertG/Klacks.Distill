// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the settings row; the next pass reads it. The start greeting mode is written only when the request carries it.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="clock">Names the time of the change</param>
public sealed class UpdateDistillSettingsCommandHandler(IDistillSettingsRepository repository, IDistillClock clock)
    : IRequestHandler<UpdateDistillSettingsCommand>
{
    public async Task<Unit> Handle(UpdateDistillSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        await repository.SaveAsync(input.NoteLanguage, input.DailyTokenBudget!.Value, clock.UtcNow, cancellationToken);
        if (input.StartGreeting is { } startGreeting)
        {
            await repository.SaveStartGreetingAsync(startGreeting, clock.UtcNow, cancellationToken);
        }

        return Unit.Value;
    }
}
