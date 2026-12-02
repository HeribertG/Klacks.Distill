// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// A proposal made in the running turn, for its card. The string form shows the kind and the counts only.
/// </summary>
/// <param name="Pending">The proposal as stored</param>
/// <param name="Notes">The notes it changes with their stored topics</param>
/// <param name="ReplacedId">The id of the proposal it replaced, or null</param>
public sealed record AssistantActionProposal(PendingAssistantAction Pending, IReadOnlyList<AssistantActionNote> Notes, Guid? ReplacedId)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Pending)).Append(" = ").Append(Pending).Append(", ");
        builder.Append(nameof(Notes)).Append(" count = ").Append(Notes?.Count ?? 0);
        return true;
    }
}
