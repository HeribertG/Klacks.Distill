// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// How one executed (or undone) action ended. The string form shows kind, outcome and the number of changed notes only.
/// </summary>
/// <param name="LogId">The audit entry it wrote, or null when none could be written</param>
/// <param name="Kind">What it changed</param>
/// <param name="Outcome">How it ended</param>
/// <param name="ChangedIds">The notes it actually changed</param>
/// <param name="BeforeValue">The value before, from the fixed domain of the kind, or null</param>
/// <param name="AfterValue">The value after, or null</param>
public sealed record AssistantActionResult(
    Guid? LogId,
    AssistantActionKind Kind,
    AssistantActionOutcome Outcome,
    IReadOnlyList<Guid> ChangedIds,
    string? BeforeValue,
    string? AfterValue)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind).Append(", ");
        builder.Append(nameof(Outcome)).Append(" = ").Append(Outcome).Append(", ");
        builder.Append(nameof(ChangedIds)).Append(" count = ").Append(ChangedIds?.Count ?? 0);
        return true;
    }
}
