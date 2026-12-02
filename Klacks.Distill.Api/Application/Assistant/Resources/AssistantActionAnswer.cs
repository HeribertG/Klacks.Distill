// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The answer of a confirm or undo route: how the action ended, with the card Distill renders (values from the fixed domain of the
/// kind, topics read by id). The string form shows kind and outcome only.
/// </summary>
/// <param name="LogId">The audit entry it wrote, or null</param>
/// <param name="Kind">What it changed</param>
/// <param name="Outcome">How it ended</param>
/// <param name="Count">How many notes it changed</param>
/// <param name="Value">The value after, or null</param>
/// <param name="Before">The value before, or null</param>
/// <param name="CanUndo">True when it can be undone from its card</param>
/// <param name="Notes">The notes with their stored topics</param>
public sealed record AssistantActionAnswer(
    Guid? LogId,
    AssistantActionKind Kind,
    AssistantActionOutcome Outcome,
    int Count,
    string? Value,
    string? Before,
    bool CanUndo,
    IReadOnlyList<AssistantActionNote> Notes)
{
    public static AssistantActionAnswer From(AssistantActionResult result, IReadOnlyList<AssistantActionNote> notes) =>
        new(
            result.LogId,
            result.Kind,
            result.Outcome,
            result.ChangedIds.Count,
            result.AfterValue,
            result.BeforeValue,
            result.LogId is not null && result.Outcome == AssistantActionOutcome.Executed && AssistantActionClassTable.CanBeUndone(result.Kind),
            notes);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind).Append(", ");
        builder.Append(nameof(Outcome)).Append(" = ").Append(Outcome);
        return true;
    }
}
