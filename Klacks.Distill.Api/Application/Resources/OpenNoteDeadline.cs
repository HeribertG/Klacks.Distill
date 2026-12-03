// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// An open note with a deadline, as the notification detector reads it: the note's id and its calendar day, nothing else. The string
/// form names the type only.
/// </summary>
/// <param name="NoteId">The id of the note</param>
/// <param name="Deadline">The calendar day of the deadline</param>
public sealed record OpenNoteDeadline(Guid NoteId, DateOnly Deadline)
{
    public override string ToString() => nameof(OpenNoteDeadline);
}
