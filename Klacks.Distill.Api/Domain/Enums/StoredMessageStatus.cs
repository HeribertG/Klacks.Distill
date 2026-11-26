// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a second read of one stored message found in the mailbox.
/// </summary>
public enum StoredMessageStatus
{
    Found = 0,
    Gone = 1,
    FolderChanged = 2,
    Unreadable = 3,
}
