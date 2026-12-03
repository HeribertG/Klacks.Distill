// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What an assistant action changes. The numbers are stored in the audit table and never change.
/// </summary>
public enum AssistantActionKind
{
    FetchNow = 1,
    NotesDone = 2,
    NotesKeptOpen = 3,
    DailyTokenLimit = 4,
    NoteLanguage = 5,
    SpokenReplies = 6,
    ReplyVoice = 7,
    AutomaticReading = 8,
    ReadingInterval = 9,
}
