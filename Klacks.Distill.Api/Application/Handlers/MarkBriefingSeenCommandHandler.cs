// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Moves the mark of the owner's last look forward to the end of the shown window (never later than now), so a note that came while
/// the briefing was open stays new.
/// </summary>
/// <param name="repository">Stores the mark; never moves it backwards</param>
/// <param name="clock">Names the current instant</param>
public sealed class MarkBriefingSeenCommandHandler(IBriefingRepository repository, IDistillClock clock) : IRequestHandler<MarkBriefingSeenCommand>
{
    public async Task<Unit> Handle(MarkBriefingSeenCommand request, CancellationToken cancellationToken)
    {
        await repository.MarkSeenAsync(BriefingWindowRule.SeenUtc(request.UntilUtc, clock.UtcNow), cancellationToken);
        return Unit.Value;
    }
}
