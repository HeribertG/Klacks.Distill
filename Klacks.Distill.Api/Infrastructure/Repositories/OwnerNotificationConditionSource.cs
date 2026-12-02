// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// The database reads of the notification detector. The notes are read from the notes table alone (no message reference, no
/// subject, no text): a note with a deadline is never stepped back by the note-state rule, so "not done" is exactly "open" for it,
/// and an expired note is left out through the one expiry predicate. The accounts are read as an id, a kind, a flag, a code and a time.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerNotificationConditionSource(DistillDbContext context) : IOwnerNotificationConditionSource
{
    public async Task<IReadOnlyList<(Guid NoteId, DateOnly Deadline)>> ListOpenDeadlinesAsync(
        DateOnly from, DateOnly to, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var rows = await context.MessageNotes.AsNoTracking()
            .Where(note => note.DoneUtc == null && note.Deadline != null && note.Deadline >= from && note.Deadline <= to)
            .Where(NoteExpiry.NotExpiredAt(nowUtc))
            .OrderBy(note => note.Deadline).ThenBy(note => note.Id)
            .Select(note => new { note.Id, note.Deadline })
            .ToListAsync(cancellationToken);
        return rows.Select(row => (row.Id, row.Deadline!.Value)).ToList();
    }

    public async Task<IReadOnlyList<(Guid AccountId, SourceKind Kind, bool NeedsSignIn, string? LastError, DateTime? LastSyncUtc)>> ListEnabledAccountStatesAsync(
        CancellationToken cancellationToken)
    {
        var rows = await context.SourceAccounts.AsNoTracking()
            .Where(account => account.IsEnabled)
            .OrderBy(account => account.Id)
            .Select(account => new { account.Id, account.Kind, account.NeedsSignIn, account.LastError, account.LastSyncUtc })
            .ToListAsync(cancellationToken);
        return rows.Select(row => (row.Id, row.Kind, row.NeedsSignIn, row.LastError, row.LastSyncUtc)).ToList();
    }
}
