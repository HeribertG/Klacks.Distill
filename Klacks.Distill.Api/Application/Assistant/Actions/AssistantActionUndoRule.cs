// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// Whether an audit entry may be undone at all: it changed something, its kind can be undone, it is not itself an undo and it was not
/// undone yet. Whether the value is still the one it set is checked when the undo runs.
/// </summary>
public static class AssistantActionUndoRule
{
    public static bool CanTry(AssistantActionLogEntry entry) =>
        entry.Outcome == AssistantActionOutcome.Executed
        && entry.Origin != AssistantActionOrigin.Undo
        && entry.UndoneBy is null
        && AssistantActionClassTable.CanBeUndone(entry.Kind);
}
