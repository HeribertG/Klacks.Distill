// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes only the daily token budget of the settings row; the note language is left as stored (or unstored). A budget outside the
/// allowed range is refused with an exception, nothing is written then.
/// </summary>
/// <param name="repository">Reads and writes the single settings row</param>
/// <param name="options">The configured fallback values, for the effective budget before the change</param>
/// <param name="clock">Names the time of the change</param>
public sealed class SetDailyTokenBudgetCommandHandler(
    IDistillSettingsRepository repository, IOptions<DistillOptions> options, IDistillClock clock)
    : IRequestHandler<SetDailyTokenBudgetCommand, int>
{
    public async Task<int> Handle(SetDailyTokenBudgetCommand request, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(request.DailyTokenBudget, DistillSettingLimits.MinDailyTokenBudget);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.DailyTokenBudget, DistillSettingLimits.MaxDailyTokenBudget);
        var before = EffectiveDistillSettingsRule.Resolve(await repository.FindAsync(cancellationToken), options.Value).DailyTokenBudget;
        await repository.SaveDailyTokenBudgetAsync(request.DailyTokenBudget, clock.UtcNow, cancellationToken);
        return before;
    }
}
