// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// What the owner asked in one turn. The string form shows the length only, never the text.
/// </summary>
/// <param name="Message">The owner's message as typed</param>
public sealed record AssistantTurnRequest(string? Message)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Message)).Append(" length = ").Append(Message?.Length ?? 0);
        return true;
    }
}
