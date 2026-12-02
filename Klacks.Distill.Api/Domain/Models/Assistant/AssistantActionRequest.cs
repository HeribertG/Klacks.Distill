// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models.Assistant;

/// <summary>
/// What an action skill asks for, after its arguments were checked. The string form shows the kind and the number of targets only.
/// </summary>
/// <param name="Kind">What the action changes</param>
/// <param name="TargetIds">The notes it changes (note actions only, otherwise empty)</param>
/// <param name="Value">The value it sets, from the fixed domain of its kind; null for fetch</param>
public sealed record AssistantActionRequest(AssistantActionKind Kind, IReadOnlyList<Guid> TargetIds, string? Value)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind).Append(", ");
        builder.Append(nameof(TargetIds)).Append(" count = ").Append(TargetIds?.Count ?? 0);
        return true;
    }
}
