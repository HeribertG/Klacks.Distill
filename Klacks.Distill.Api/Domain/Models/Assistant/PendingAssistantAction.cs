// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models.Assistant;

/// <summary>
/// An action the assistant proposed and the owner has not confirmed yet. It lives in memory only and is gone after a restart. The
/// string form shows the kind and the number of targets only.
/// </summary>
/// <param name="Id">The id the card and the owner's confirmation name</param>
/// <param name="Kind">What the action changes</param>
/// <param name="TargetIds">The notes it changes (note actions only, otherwise empty)</param>
/// <param name="Value">The value it sets, from the fixed domain of its kind</param>
/// <param name="BeforeValue">The value before, as read when it was proposed (settings only), or null</param>
/// <param name="ExpiresUtc">After this time it can no longer be confirmed</param>
public sealed record PendingAssistantAction(
    Guid Id,
    AssistantActionKind Kind,
    IReadOnlyList<Guid> TargetIds,
    string? Value,
    string? BeforeValue,
    DateTime ExpiresUtc)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind).Append(", ");
        builder.Append(nameof(TargetIds)).Append(" count = ").Append(TargetIds?.Count ?? 0);
        return true;
    }
}
