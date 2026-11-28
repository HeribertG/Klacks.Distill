// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the retention purge does with a reference: <see cref="Remove"/> deletes the row (its note goes with it),
/// <see cref="Bare"/> deletes the note and keeps only the ids and times of a mail reference (state
/// <see cref="ProcessingState.Expired"/>, no text, no Message-ID), <see cref="DeleteNoteOnly"/> deletes the note and leaves a chat
/// reference unchanged until its message is older than the retention floor. Never stored.
/// </summary>
public enum PurgeAction
{
    Remove = 0,
    Bare = 1,
    DeleteNoteOnly = 2,
}
