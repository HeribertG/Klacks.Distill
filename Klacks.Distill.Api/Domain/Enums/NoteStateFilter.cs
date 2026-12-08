// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The state filter of the note list. <see cref="Open"/> holds the open notes; <see cref="Done"/> the done ones together with the
/// stepped-back ones (the UI's tab «Erledigt», owner decision of 2026-12-08); <see cref="SteppedBack"/> only the stepped-back ones (the
/// UI's filter «Gelesen oder verschoben»); <see cref="All"/> every note. <see cref="All"/> is a filter only and never the state of a
/// note.
/// </summary>
public enum NoteStateFilter
{
    Open = 0,
    SteppedBack = 1,
    Done = 2,
    All = 3,
}
