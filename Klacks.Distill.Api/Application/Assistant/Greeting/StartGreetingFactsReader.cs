// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// Counts the facts of a full greeting. The notes come only through the model-facing read repository, so a note excluded from AI and a
/// note of a notify-only account are not counted; a day is the installation's day. The two hints about accounts come from the open,
/// due situations of the owner notifications overview (a fetch failure is due only after it lasted for hours, a lost sign-in at once),
/// which holds counts and dates only. Numbers and one yes/no only: no name, account, sender or note text is read here.
/// </summary>
/// <param name="notes">Counts the notes the assistant may see</param>
/// <param name="overview">Reads the owner notifications that are open and due, grouped by kind</param>
/// <param name="clock">Names the installation's day and the current instant</param>
public sealed class StartGreetingFactsReader(
    IAssistantReadRepository notes, IRequestHandler<ListOpenOwnerNotificationsQuery, OwnerNotificationOverview> overview, IDistillClock clock)
{
    public async Task<StartGreetingFacts> ReadAsync(DateTime sinceUtc, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var tomorrow = today.AddDays(1);
        var open = new AssistantNoteQuery { State = NoteStateFilter.Open };
        var newNotes = await notes.CountNotesAsync(open with { ReceivedSinceUtc = sinceUtc }, cancellationToken);
        var openNotes = await notes.CountNotesAsync(open, cancellationToken);
        var dueToday = await notes.CountNotesAsync(open with { DeadlineFrom = today, DeadlineBefore = tomorrow }, cancellationToken);
        var dueTomorrow = await notes.CountNotesAsync(
            open with { DeadlineFrom = tomorrow, DeadlineBefore = tomorrow.AddDays(1) }, cancellationToken);
        var overdue = await notes.CountNotesAsync(open with { DeadlineBefore = today }, cancellationToken);
        var urgent = await notes.CountNotesAsync(open with { MinImportance = StartGreetingDefaults.UrgentFromImportance }, cancellationToken);

        var groups = (await overview.Handle(new ListOpenOwnerNotificationsQuery(), cancellationToken)).Groups;
        return new StartGreetingFacts(
            newNotes,
            openNotes,
            dueToday,
            dueTomorrow,
            overdue,
            urgent,
            groups.Where(group => group.Kind == OwnerNotificationKind.FetchFailing).Sum(group => group.Count),
            groups.Any(group => group.Kind == OwnerNotificationKind.SignInLost && group.Count > 0));
    }
}
