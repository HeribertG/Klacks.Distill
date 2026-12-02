// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// An action that ran (or was cancelled), for its card. The string form shows the result and the counts only.
/// </summary>
/// <param name="Result">How it ended</param>
/// <param name="Notes">The notes it names with their stored topics</param>
/// <param name="PendingId">The proposal it came from, or null for a direct action</param>
public sealed record AssistantActionExecution(AssistantActionResult Result, IReadOnlyList<AssistantActionNote> Notes, Guid? PendingId)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Result)).Append(" = ").Append(Result).Append(", ");
        builder.Append(nameof(Notes)).Append(" count = ").Append(Notes?.Count ?? 0);
        return true;
    }
}
