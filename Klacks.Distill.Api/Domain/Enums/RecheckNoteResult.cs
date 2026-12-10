// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum RecheckNoteResult
{
    Rechecked = 0,
    NoteNotFound = 1,
    NotMailNote = 2,
    RateLimited = 3,
}
