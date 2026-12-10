// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Why a note is where it is. Open notes that were not read in their source and are not kept open have no reason (null).
/// <see cref="AnsweredInSource"/>: the owner answered the mail (or, feature F37, the Telegram or Slack message) and its account counts that as done. <see cref="AnsweredTaskOpen"/>: the
/// owner answered the mail, but its account does not count that as done, so the note stays open.
/// </summary>
public enum NoteStateReason
{
    DoneByYou = 0,
    ReadInSource = 1,
    GoneFromInbox = 2,
    HeldByAction = 3,
    HeldByDeadline = 4,
    KeptOpenByYou = 5,
    DeletedInSource = 6,
    AnsweredInSource = 7,
    AnsweredTaskOpen = 8,
}
