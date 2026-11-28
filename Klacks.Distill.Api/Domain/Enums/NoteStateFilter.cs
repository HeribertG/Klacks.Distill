// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The state tab of the note list: one <see cref="NoteState"/>, or <see cref="All"/>. <see cref="All"/> is a filter only and never
/// the state of a note.
/// </summary>
public enum NoteStateFilter
{
    Open = 0,
    SteppedBack = 1,
    Done = 2,
    All = 3,
}
