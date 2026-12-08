// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a pass last saw about whether the owner read a message in its own application. <see cref="Gone"/>: the message is no longer
/// in the mailbox folder under the same UIDVALIDITY and was not found in the trash, so it counts as moved (mail only).
/// <see cref="Deleted"/>: the message left the folder and the pass found it in the mailbox's trash folder (mail only). Stored as a
/// small integer: append new values at the end, never renumber.
/// </summary>
public enum SourceReadState : short
{
    Unknown = 0,
    Unread = 1,
    Read = 2,
    Gone = 3,
    Deleted = 4,
}
