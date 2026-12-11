// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads the new notes of the briefing from the model-facing note join (<see cref="AiEligibleNoteRows"/>), so a note excluded from AI,
/// of a notify-only account or expired never shows; only notes in the Open state count (done, and read, moved or answered in their
/// source, are out). "New" means written strictly after the instant given. The mark of the last look lives in its single row and only
/// moves forward, in one statement that also wins a race of two inserts.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="options">Tells whether the retention purge is on, which decides whether an expired note is hidden</param>
/// <param name="timeProvider">Names the time at which a note counts as expired</param>
public sealed class BriefingRepository(DistillDbContext context, IOptions<DistillOptions> options, TimeProvider timeProvider)
    : IBriefingRepository
{
    public async Task<DateTime?> FindSeenUtcAsync(CancellationToken cancellationToken) =>
        await context.BriefingMarks.AsNoTracking()
            .Where(mark => mark.Id == SingleRowIds.BriefingMark)
            .Select(mark => (DateTime?)mark.SeenUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task MarkSeenAsync(DateTime seenUtc, CancellationToken cancellationToken) =>
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO briefing_mark (id, seen_utc) VALUES ({SingleRowIds.BriefingMark}, {seenUtc})
            ON CONFLICT (id) DO UPDATE SET seen_utc = GREATEST(briefing_mark.seen_utc, EXCLUDED.seen_utc)
            """,
            cancellationToken);

    public async Task<int> CountNewNotesAsync(DateTime sinceUtc, CancellationToken cancellationToken) =>
        await NewNotes(sinceUtc).CountAsync(cancellationToken);

    public async Task<IReadOnlyList<BriefingNote>> ListNewNotesAsync(
        DateTime sinceUtc, DateOnly today, int take, CancellationToken cancellationToken) =>
        await NewNotes(sinceUtc)
            .OrderByDescending(row => row.Note.Importance >= BriefingDefaults.UrgentFromImportance
                || (row.Note.Deadline != null && row.Note.Deadline <= today))
            .ThenByDescending(row => row.Note.Importance)
            .ThenByDescending(row => row.Note.CreatedUtc)
            .ThenBy(row => row.Message.Id)
            .Take(take)
            .Select(row => new BriefingNote(
                row.Message.Id,
                row.Note.CreatedUtc,
                row.Message.Platform,
                row.Account.Id,
                row.Account.DisplayName,
                row.Message.SenderName,
                row.Note.Topic,
                row.Note.Briefing,
                row.Note.Importance,
                row.Note.Deadline))
            .ToListAsync(cancellationToken);

    private IQueryable<AssistantNoteRow> NewNotes(DateTime sinceUtc) =>
        AssistantNoteStatePredicates.InState(
                AiEligibleNoteRows.Query(context, options.Value.NotePurgeEnabled, timeProvider.GetUtcNow().UtcDateTime),
                NoteStateFilter.Open)
            .Where(row => row.Note.CreatedUtc > sinceUtc);
}
