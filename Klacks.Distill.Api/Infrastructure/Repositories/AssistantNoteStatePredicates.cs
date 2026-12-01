// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// The three state tabs of a note as database predicates on <see cref="AssistantNoteRow"/>, the SQL mirror of
/// <see cref="Domain.Services.NoteStateRule"/>. Each is written out on its own; <c>AssistantReadRepositoryTests</c> checks all three
/// against the rule on every combination of the facts. Kept apart from <c>NoteRowQuery</c>, which belongs to the owner's own list.
/// </summary>
internal static class AssistantNoteStatePredicates
{
    internal static readonly Expression<Func<AssistantNoteRow, bool>> IsDone = row => row.Note.DoneUtc != null;

    internal static readonly Expression<Func<AssistantNoteRow, bool>> IsSteppedBack = row =>
        row.Note.DoneUtc == null
        && row.Note.KeptOpenUtc == null
        && row.Account.StepBackWhenRead
        && (row.Note.SourceReadState == SourceReadState.Read || row.Note.SourceReadState == SourceReadState.Gone)
        && row.Note.ExpectedAction == null
        && row.Note.Deadline == null;

    internal static readonly Expression<Func<AssistantNoteRow, bool>> IsOpen = row =>
        row.Note.DoneUtc == null
        && (row.Note.KeptOpenUtc != null
            || !row.Account.StepBackWhenRead
            || (row.Note.SourceReadState != SourceReadState.Read && row.Note.SourceReadState != SourceReadState.Gone)
            || row.Note.ExpectedAction != null
            || row.Note.Deadline != null);

    internal static IQueryable<AssistantNoteRow> InState(IQueryable<AssistantNoteRow> rows, NoteStateFilter state) => state switch
    {
        NoteStateFilter.Open => rows.Where(IsOpen),
        NoteStateFilter.SteppedBack => rows.Where(IsSteppedBack),
        NoteStateFilter.Done => rows.Where(IsDone),
        NoteStateFilter.All => rows,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };
}
