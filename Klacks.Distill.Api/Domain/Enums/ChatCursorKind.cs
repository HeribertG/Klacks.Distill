// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a chat cursor tracks. <see cref="DialogList"/> is the one row per Telegram account whose last activity time is the watermark of
/// the dialog-list scan. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum ChatCursorKind
{
    Conversation = 0,
    Thread = 1,
    MentionSearch = 2,
    OwnMessageSearch = 3,
    DialogList = 4,
}
