// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How a change of the name list ended: saved; no such entry; the term is empty once cleaned or already in the list (letter case
/// ignored); a mishearing is empty or too long once cleaned; the list already holds the most entries.
/// </summary>
public enum SpeechGlossaryWriteOutcome
{
    Saved,
    NotFound,
    TermNotValid,
    TermTaken,
    MishearingNotValid,
    LimitReached,
}
