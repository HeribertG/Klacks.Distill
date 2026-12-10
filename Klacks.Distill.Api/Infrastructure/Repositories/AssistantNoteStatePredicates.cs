// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// The state filters of a note as database predicates on <see cref="AssistantNoteRow"/>, the SQL mirror of
/// <see cref="Domain.Services.NoteStateRule"/>: Open, Done (done by the owner, together with the stepped-back notes that Distill took
/// out of Open because they were read, moved, deleted or answered in their source), SteppedBack (only those) and All. Each is written out on its own;
/// <c>AssistantReadRepositoryTests</c> checks them against the rule on every combination of the facts. Kept apart from <c>NoteRowQuery</c>, which belongs to the owner's own list.
/// </summary>
internal static class AssistantNoteStatePredicates
{
    internal static readonly Expression<Func<AssistantNoteRow, bool>> IsDoneOrSteppedBack = row =>
        row.Note.DoneUtc != null
        || (row.Note.KeptOpenUtc == null
            && ((row.Account.StepBackWhenAnswered && row.Note.SourceAnswered)
                || (row.Account.StepBackWhenRead
                    && (row.Note.SourceReadState == SourceReadState.Deleted
                        || ((row.Note.SourceReadState == SourceReadState.Read || row.Note.SourceReadState == SourceReadState.Gone)
                            && row.Note.ExpectedAction == null
                            && row.Note.Deadline == null)))));

    internal static readonly Expression<Func<AssistantNoteRow, bool>> IsSteppedBack = row =>
        row.Note.DoneUtc == null
        && row.Note.KeptOpenUtc == null
        && ((row.Account.StepBackWhenAnswered && row.Note.SourceAnswered)
            || (row.Account.StepBackWhenRead
                && (row.Note.SourceReadState == SourceReadState.Deleted
                    || ((row.Note.SourceReadState == SourceReadState.Read || row.Note.SourceReadState == SourceReadState.Gone)
                        && row.Note.ExpectedAction == null
                        && row.Note.Deadline == null))));

    internal static readonly Expression<Func<AssistantNoteRow, bool>> IsOpen = row =>
        row.Note.DoneUtc == null
        && (row.Note.KeptOpenUtc != null
            || ((!row.Account.StepBackWhenAnswered || !row.Note.SourceAnswered)
                && (!row.Account.StepBackWhenRead
                    || (row.Note.SourceReadState != SourceReadState.Deleted
                        && ((row.Note.SourceReadState != SourceReadState.Read && row.Note.SourceReadState != SourceReadState.Gone)
                            || row.Note.ExpectedAction != null
                            || row.Note.Deadline != null)))));

    internal static IQueryable<AssistantNoteRow> InState(IQueryable<AssistantNoteRow> rows, NoteStateFilter state) => state switch
    {
        NoteStateFilter.Open => rows.Where(IsOpen),
        NoteStateFilter.SteppedBack => rows.Where(IsSteppedBack),
        NoteStateFilter.Done => rows.Where(IsDoneOrSteppedBack),
        NoteStateFilter.All => rows,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };
}
