// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// A fact about a note the UI shows as a badge (design S5–S7): the sender restricted previews of the chat, the sender deleted the
/// message for everyone after it was noted, or the message disappears or can be viewed once (no text kept). Stored as a number:
/// append new values at the end, never renumber.
/// </summary>
public enum NoteNotice
{
    None = 0,
    PreviewRestrictedBySender = 1,
    DeletedBySender = 2,
    DisappearingOrViewOnce = 3,
}
