// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Where a note stands for the owner. Computed from the stored facts by <see cref="Services.NoteStateRule"/>; never stored.
/// </summary>
public enum NoteState
{
    Open = 0,
    SteppedBack = 1,
    Done = 2,
}
