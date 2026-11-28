// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Writes the owner's two facts on notes and counts notes by state. Each write is one UPDATE of its own column on
/// <c>message_note</c>, filtered by the message reference id only: a pass that writes the <c>source_*</c> columns of the same row at
/// the same moment neither loses nor overwrites anything (two writers, disjoint columns, one row lock). A set keeps a time stored
/// earlier (<c>COALESCE</c>), so a repeated click is harmless. The counts read one snapshot, limited to the notes created up to the
/// list time. "Mark all shown done" counts and updates in one REPEATABLE READ transaction, over one query of the notes created up to
/// the list time the UI sends back: a note created later or committed after its snapshot is not marked, and a concurrent change or
/// removal of one of its notes (<c>40001</c>) means the list changed; nothing is marked then. References are read only through
/// <see cref="NoteRowQuery.All"/> (display only).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class NoteStateRepository(DistillDbContext context) : INoteStateRepository
{
    private static readonly MarkShownNotesDoneOutcome ListChanged = new(MarkShownNotesDoneResult.CountChanged, 0);

    public async Task<bool> SetFactAsync(Guid messageRefId, NoteFact fact, DateTime? setUtc, CancellationToken cancellationToken)
    {
        var notes = context.MessageNotes.Where(note => note.MessageRefId == messageRefId);
        var updated = (fact, setUtc) switch
        {
            (NoteFact.Done, null) => await notes.ExecuteUpdateAsync(
                setters => setters.SetProperty(note => note.DoneUtc, (DateTime?)null), cancellationToken),
            (NoteFact.Done, _) => await notes.ExecuteUpdateAsync(
                setters => setters.SetProperty(note => note.DoneUtc, note => note.DoneUtc ?? setUtc), cancellationToken),
            (NoteFact.KeptOpen, null) => await notes.ExecuteUpdateAsync(
                setters => setters.SetProperty(note => note.KeptOpenUtc, (DateTime?)null), cancellationToken),
            (NoteFact.KeptOpen, _) => await notes.ExecuteUpdateAsync(
                setters => setters.SetProperty(note => note.KeptOpenUtc, note => note.KeptOpenUtc ?? setUtc), cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, null),
        };
        return updated > 0;
    }

    public async Task<NoteStateCounts> CountByStateAsync(NoteSelection selection, DateTime listedAtUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var rows = NoteRowQuery.CreatedUpTo(NoteRowQuery.Filtered(context, selection), listedAtUtc);
        var open = await NoteRowQuery.InState(rows, NoteStateFilter.Open).CountAsync(cancellationToken);
        var steppedBack = await NoteRowQuery.InState(rows, NoteStateFilter.SteppedBack).CountAsync(cancellationToken);
        var done = await NoteRowQuery.InState(rows, NoteStateFilter.Done).CountAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new NoteStateCounts(open, steppedBack, done, listedAtUtc);
    }

    public async Task<MarkShownNotesDoneOutcome> MarkShownDoneAsync(
        NoteSelection selection, NoteStateFilter state, int shownCount, DateTime listedAtUtc, DateTime doneUtc,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
            var shown = NoteRowQuery.InState(NoteRowQuery.CreatedUpTo(NoteRowQuery.Filtered(context, selection), listedAtUtc), state);
            if (await shown.CountAsync(cancellationToken) != shownCount)
            {
                return ListChanged;
            }

            var shownIds = shown.Select(row => row.Note.Id);
            DateTime? doneAt = doneUtc;
            var marked = await context.MessageNotes
                .Where(note => shownIds.Contains(note.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(note => note.DoneUtc, note => note.DoneUtc ?? doneAt), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.Marked, marked);
        }
        catch (Exception exception) when (IsSerializationFailure(exception))
        {
            return ListChanged;
        }
    }

    private static bool IsSerializationFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
            {
                return true;
            }
        }

        return false;
    }
}
