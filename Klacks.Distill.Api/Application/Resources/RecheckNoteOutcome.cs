// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The outcome of one recheck of a mail note.
/// </summary>
/// <param name="Result">Rechecked (also when nothing needed asking), the note does not exist, it is no mail note, or rate limited</param>
/// <param name="Note">The note as the list shows it after the recheck, only when rechecked</param>
/// <param name="RetryAfterSeconds">The wait until this note may be rechecked again, only when rate limited</param>
public sealed record RecheckNoteOutcome(RecheckNoteResult Result, NoteListItem? Note = null, int? RetryAfterSeconds = null)
{
    public static RecheckNoteOutcome Rechecked(NoteListItem note) => new(RecheckNoteResult.Rechecked, note);

    public static RecheckNoteOutcome NotFound() => new(RecheckNoteResult.NoteNotFound);

    public static RecheckNoteOutcome NotMailNote() => new(RecheckNoteResult.NotMailNote);

    public static RecheckNoteOutcome RateLimited(int retryAfterSeconds) => new(RecheckNoteResult.RateLimited, RetryAfterSeconds: retryAfterSeconds);
}
