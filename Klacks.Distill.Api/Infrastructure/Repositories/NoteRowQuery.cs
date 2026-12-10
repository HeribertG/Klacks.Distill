// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// The one query of notes for the UI. <see cref="All"/> joins every note with its message reference and account. <see cref="Filtered"/>
/// narrows it by the list filters, <see cref="CreatedUpTo"/> by the list time of the counts (the note's creation on the server,
/// inclusive), <see cref="InState"/> by the state tab: Open, Done (the notes done by the owner and the stepped-back ones, which
/// Distill took out of Open itself because they were read, moved, deleted or answered in their source), SteppedBack (only those, the filter
/// "read, moved or deleted") or All. <see cref="NotExpiredAt"/> leaves out the notes whose 90 days are over at the
/// given time (<see cref="NoteExpiry.NotExpiredAt"/>, the exact complement of the purge's predicate, applied to the row's note), applied while the retention purge is
/// switched on. The predicates of the four state filters (Open, SteppedBack, Done = done or stepped back) are the SQL mirror of
/// <see cref="Domain.Services.NoteStateRule"/>; each is written out on its own, so that a slip in one is not hidden by the others,
/// and <c>NoteStateSqlAgreementTests</c> pins each of them to the rule. Display and the owner's own facts only: nothing selected here ever
/// reaches a model.
/// </summary>
internal static class NoteRowQuery
{
    private const string RowParameterName = "row";

    private static readonly Expression<Func<NoteRow, bool>> IsSteppedBack = row =>
        row.Note.DoneUtc == null
        && row.Note.KeptOpenUtc == null
        && ((row.Account.StepBackWhenAnswered && row.Note.SourceAnswered)
            || (row.Account.StepBackWhenRead
                && (row.Note.SourceReadState == SourceReadState.Deleted
                    || ((row.Note.SourceReadState == SourceReadState.Read || row.Note.SourceReadState == SourceReadState.Gone)
                        && row.Note.ExpectedAction == null
                        && row.Note.Deadline == null))));

    private static readonly Expression<Func<NoteRow, bool>> IsDoneOrSteppedBack = row =>
        row.Note.DoneUtc != null
        || (row.Note.KeptOpenUtc == null
            && ((row.Account.StepBackWhenAnswered && row.Note.SourceAnswered)
                || (row.Account.StepBackWhenRead
                    && (row.Note.SourceReadState == SourceReadState.Deleted
                        || ((row.Note.SourceReadState == SourceReadState.Read || row.Note.SourceReadState == SourceReadState.Gone)
                            && row.Note.ExpectedAction == null
                            && row.Note.Deadline == null)))));

    private static readonly Expression<Func<NoteRow, bool>> IsOpen = row =>
        row.Note.DoneUtc == null
        && (row.Note.KeptOpenUtc != null
            || ((!row.Account.StepBackWhenAnswered || !row.Note.SourceAnswered)
                && (!row.Account.StepBackWhenRead
                    || (row.Note.SourceReadState != SourceReadState.Deleted
                        && ((row.Note.SourceReadState != SourceReadState.Read && row.Note.SourceReadState != SourceReadState.Gone)
                            || row.Note.ExpectedAction != null
                            || row.Note.Deadline != null)))));

    internal static IQueryable<NoteRow> All(DistillDbContext context) =>
        from note in context.MessageNotes.AsNoTracking()
        join message in context.MessageRefs.AsNoTracking() on note.MessageRefId equals message.Id
        join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
        select new NoteRow { Note = note, Message = message, Account = account };

    internal static IQueryable<NoteRow> Filtered(DistillDbContext context, NoteSelection selection)
    {
        var rows = All(context);
        if (selection.MinImportance is { } minImportance)
        {
            rows = rows.Where(row => row.Note.Importance >= minImportance);
        }

        if (selection.Kind is { } kind)
        {
            rows = rows.Where(row => row.Note.Kind == kind);
        }

        if (selection.AccountId is { } accountId)
        {
            rows = rows.Where(row => row.Account.Id == accountId);
        }

        if (selection.HasDeadline is { } hasDeadline)
        {
            rows = hasDeadline ? rows.Where(row => row.Note.Deadline != null) : rows.Where(row => row.Note.Deadline == null);
        }

        if (selection.Service is { } service)
        {
            rows = rows.Where(row => row.Message.ServiceKey == service && row.Message.ServiceAuthenticity == ServiceAuthenticity.Verified);
        }

        if (selection.ReceivedBefore is { } receivedBefore)
        {
            var beforeUtc = receivedBefore.UtcDateTime;
            rows = rows.Where(row => row.Message.ReceivedUtc < beforeUtc);
        }

        foreach (var term in SearchTerms.Split(selection.Search))
        {
            var pattern = LikePattern.Contains(term);
            rows = rows.Where(row =>
                EF.Functions.ILike(row.Note.Topic, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Note.Gist, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Note.ExpectedAction!, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Message.SenderName, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Message.SenderAddress, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Message.Subject, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.Account.DisplayName, pattern, LikePattern.EscapeCharacter));
        }

        return rows;
    }

    internal static IQueryable<NoteRow> CreatedUpTo(IQueryable<NoteRow> rows, DateTime listedAtUtc) =>
        rows.Where(row => row.Note.CreatedUtc <= listedAtUtc);

    internal static IQueryable<NoteRow> NotExpiredAt(IQueryable<NoteRow> rows, DateTime atUtc)
    {
        var row = Expression.Parameter(typeof(NoteRow), RowParameterName);
        var noteOfRow = Expression.Property(row, nameof(NoteRow.Note));
        var notExpired = Expression.Invoke(NoteExpiry.NotExpiredAt(atUtc), noteOfRow);
        return rows.Where(Expression.Lambda<Func<NoteRow, bool>>(notExpired, row));
    }

    internal static IQueryable<NoteRow> InState(IQueryable<NoteRow> rows, NoteStateFilter state) => state switch
    {
        NoteStateFilter.Open => rows.Where(IsOpen),
        NoteStateFilter.SteppedBack => rows.Where(IsSteppedBack),
        NoteStateFilter.Done => rows.Where(IsDoneOrSteppedBack),
        NoteStateFilter.All => rows,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };
}
