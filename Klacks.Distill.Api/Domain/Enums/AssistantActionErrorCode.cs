// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Why an action route refused: the card is not open (unknown, taken, cancelled or expired), the audit entry does not exist, the entry
/// cannot be undone, the value changed since, or the write failed.
/// </summary>
public enum AssistantActionErrorCode
{
    ActionNotOpen,
    ActionNotFound,
    NotUndoable,
    ChangedMeanwhile,
    Failed,
}
