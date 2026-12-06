// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the settings row; the next pass reads it. The start greeting mode is written only when the request carries it. A restricted
/// session that asks for a higher budget than the effective one (stored row merged with the configuration) is refused and nothing is
/// stored, not even the language.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="options">The configured fallback values, for the effective budget</param>
/// <param name="clock">Names the time of the change</param>
public sealed class UpdateDistillSettingsCommandHandler(
    IDistillSettingsRepository repository, IOptions<DistillOptions> options, IDistillClock clock)
    : IRequestHandler<UpdateDistillSettingsCommand, UpdateDistillSettingsResult>
{
    public async Task<UpdateDistillSettingsResult> Handle(UpdateDistillSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var budget = input.DailyTokenBudget!.Value;
        if (request.RecoveryRestricted)
        {
            var current = EffectiveDistillSettingsRule.Resolve(await repository.FindAsync(cancellationToken), options.Value).DailyTokenBudget;
            if (!DailyTokenBudgetRules.MayChange(request.RecoveryRestricted, current, budget))
            {
                return UpdateDistillSettingsResult.BudgetRaiseRefused;
            }
        }

        await repository.SaveAsync(input.NoteLanguage, budget, clock.UtcNow, cancellationToken);
        if (input.StartGreeting is { } startGreeting)
        {
            await repository.SaveStartGreetingAsync(startGreeting, clock.UtcNow, cancellationToken);
        }

        return UpdateDistillSettingsResult.Saved;
    }
}
