// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// The one join of the notes that may reach a model or a model-facing view (the assistant and the briefing): the reference is not
/// excluded from AI (<c>AiEligible()</c>), the account's effective mode is Distill now, and while the retention purge is on an expired
/// note is left out like in the owner's list, also before the purge has deleted it. Read without tracking.
/// </summary>
internal static class AiEligibleNoteRows
{
    /// <param name="context">Database context of the current scope</param>
    /// <param name="purgeEnabled">Whether the retention purge is on, which decides whether an expired note is hidden</param>
    /// <param name="nowUtc">The instant at which a note counts as expired</param>
    internal static IQueryable<AssistantNoteRow> Query(DistillDbContext context, bool purgeEnabled, DateTime nowUtc)
    {
        var notes = context.MessageNotes.AsNoTracking();
        if (purgeEnabled)
        {
            notes = notes.Where(NoteExpiry.NotExpiredAt(nowUtc));
        }

        return from note in notes
               join message in context.MessageRefs.AiEligible().AsNoTracking() on note.MessageRefId equals message.Id
               join account in context.SourceAccounts.AsNoTracking().InDistillMode() on message.SourceAccountId equals account.Id
               select new AssistantNoteRow { Note = note, Message = message, Account = account };
    }
}
