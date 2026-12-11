// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Builds the briefing since the owner's last look without any model call: the stored sentences (or the topics) of the new open notes
/// that may reach a model, at most seven, the urgent and then the most important ones chosen, then shown with the urgent group first and grouped by sender.
/// </summary>
/// <param name="repository">Reads the new notes and the mark of the last look</param>
/// <param name="settings">Gives the effective pause</param>
/// <param name="clock">Names the current instant and the installation's day (for "due today")</param>
public sealed class GetBriefingQueryHandler(IBriefingRepository repository, IDistillSettingsProvider settings, IDistillClock clock)
    : IRequestHandler<GetBriefingQuery, BriefingAnswer>
{
    public async Task<BriefingAnswer> Handle(GetBriefingQuery request, CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;
        var pauseHours = (await settings.GetAsync(cancellationToken)).BriefingPauseHours;
        var seenUtc = await repository.FindSeenUtcAsync(cancellationToken);
        var sinceUtc = BriefingWindowRule.SinceUtc(seenUtc, nowUtc);
        var count = await repository.CountNewNotesAsync(sinceUtc, cancellationToken);
        var today = clock.Today;
        IReadOnlyList<BriefingNote> notes = count == 0
            ? []
            : await repository.ListNewNotesAsync(sinceUtc, today, BriefingDefaults.MaxPoints, cancellationToken);
        var points = BriefingPointOrder.Arrange(notes, today);
        return new BriefingAnswer(
            count > 0 && BriefingWindowRule.IsDue(seenUtc, nowUtc, pauseHours), sinceUtc, nowUtc, count, points, pauseHours);
    }
}
