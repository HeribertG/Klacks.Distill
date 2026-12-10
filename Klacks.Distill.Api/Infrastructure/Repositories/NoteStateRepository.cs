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
/// the same moment neither loses nor overwrites anything (two writers, disjoint columns, one row lock). Reopening is one UPDATE of
/// both owner columns that reads the read state of the same row under its row lock. A set keeps a time stored
/// earlier (<c>COALESCE</c>), so a repeated click is harmless. The counts read one snapshot, limited to the notes created up to the
/// list time, and give for the Open and the stepped-back set a digest computed in the database: <c>md5</c> of the note ids in uuid
/// order, joined by commas (<c>string_agg … ORDER BY</c>), and of the empty text for an empty set. "Mark all shown done" reads the
/// count and the digest of the same set in one statement and updates in one REPEATABLE READ transaction, over one query of the notes
/// created up to the list time the UI sends back: any other count or digest means the set changed (also a swap of equal size, or a
/// note stamped before the list time but committed after the counts), and a concurrent change or removal of one of its notes
/// (<c>40001</c>) means the same, and so does a deadlock with a concurrent delete such as the retention purge (<c>40P01</c>); nothing
/// is marked then. While the retention purge is on, the counts and the bulk both leave out the notes whose 90 days are over at the list
/// time, so they read the same set. References are read only through <see cref="NoteRowQuery.All"/> (display
/// only).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class NoteStateRepository(DistillDbContext context) : INoteStateRepository
{
    private const string OneRowSql = "SELECT 1 AS \"Value\"";
    private const string IdSeparator = ",";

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

    public async Task<bool> ReopenAsync(Guid messageRefId, DateTime keptOpenUtc, CancellationToken cancellationToken)
    {
        DateTime? keptOpenAt = keptOpenUtc;
        var updated = await context.MessageNotes
            .Where(note => note.MessageRefId == messageRefId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(note => note.DoneUtc, (DateTime?)null)
                    .SetProperty(
                        note => note.KeptOpenUtc,
                        note => note.SourceReadState == SourceReadState.Read
                                || note.SourceReadState == SourceReadState.Gone
                                || note.SourceReadState == SourceReadState.Deleted
                                || note.SourceAnswered
                            ? note.KeptOpenUtc ?? keptOpenAt
                            : note.KeptOpenUtc),
                cancellationToken);
        return updated > 0;
    }

    public async Task<NoteStateCounts> CountByStateAsync(
        NoteSelection selection, DateTime listedAtUtc, CancellationToken cancellationToken, bool hideExpired = false)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var rows = NoteRowQuery.CreatedUpTo(NoteRowQuery.Filtered(context, selection), listedAtUtc);
        if (hideExpired)
        {
            rows = NoteRowQuery.NotExpiredAt(rows, listedAtUtc);
        }

        var open = await Summarize(NoteRowQuery.InState(rows, NoteStateFilter.Open)).SingleAsync(cancellationToken);
        var steppedBack = await Summarize(NoteRowQuery.InState(rows, NoteStateFilter.SteppedBack)).SingleAsync(cancellationToken);
        var done = await NoteRowQuery.InState(rows, NoteStateFilter.Done).CountAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new NoteStateCounts(open.Count, steppedBack.Count, done, listedAtUtc, open.Digest, steppedBack.Digest);
    }

    public async Task<MarkShownNotesDoneOutcome> MarkShownDoneAsync(
        NoteSelection selection, NoteStateFilter state, int shownCount, string shownDigest, DateTime listedAtUtc, DateTime doneUtc,
        CancellationToken cancellationToken, bool hideExpired = false)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
            var listed = NoteRowQuery.CreatedUpTo(NoteRowQuery.Filtered(context, selection), listedAtUtc);
            if (hideExpired)
            {
                listed = NoteRowQuery.NotExpiredAt(listed, listedAtUtc);
            }

            var shown = NoteRowQuery.InState(listed, state);
            var now = await Summarize(shown).SingleAsync(cancellationToken);
            if (now.Count != shownCount || !string.Equals(now.Digest, shownDigest, StringComparison.Ordinal))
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
        catch (Exception exception) when (IsConcurrencyFailure(exception))
        {
            return ListChanged;
        }
    }

    private IQueryable<NoteSetSummary> Summarize(IQueryable<NoteRow> rows) =>
        context.Database.SqlQueryRaw<int>(OneRowSql).Select(_ => new NoteSetSummary(
            rows.Count(),
            PostgresFunctions.Md5(
                rows.GroupBy(_ => true)
                    .Select(all => string.Join(IdSeparator, all.OrderBy(row => row.Note.Id).Select(row => row.Note.Id.ToString())))
                    .FirstOrDefault() ?? string.Empty)));

    private static bool IsConcurrencyFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected })
            {
                return true;
            }
        }

        return false;
    }
}
