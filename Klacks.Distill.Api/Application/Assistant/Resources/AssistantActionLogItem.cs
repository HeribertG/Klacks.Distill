// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// One entry of the audit of the assistant's actions as the client sees it. The values come from the fixed domain of the kind; the
/// notes are named by id only. The string form shows id, kind and outcome only.
/// </summary>
/// <param name="Id">The id of the entry, which the undo route names</param>
/// <param name="CreatedUtc">When the action ran</param>
/// <param name="Kind">What it changed</param>
/// <param name="Origin">What started it</param>
/// <param name="Outcome">How it ended</param>
/// <param name="TargetCount">How many notes it changed</param>
/// <param name="NoteIds">The notes it changed</param>
/// <param name="BeforeValue">The value before, or null</param>
/// <param name="AfterValue">The value after, or null</param>
/// <param name="Undone">True when it was undone</param>
/// <param name="CanUndo">True when an undo may be tried (it ran, can be undone and was not undone yet)</param>
public sealed record AssistantActionLogItem(
    Guid Id,
    DateTime CreatedUtc,
    AssistantActionKind Kind,
    AssistantActionOrigin Origin,
    AssistantActionOutcome Outcome,
    int TargetCount,
    IReadOnlyList<Guid> NoteIds,
    string? BeforeValue,
    string? AfterValue,
    bool Undone,
    bool CanUndo)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id).Append(", ");
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind).Append(", ");
        builder.Append(nameof(Outcome)).Append(" = ").Append(Outcome);
        return true;
    }
}
