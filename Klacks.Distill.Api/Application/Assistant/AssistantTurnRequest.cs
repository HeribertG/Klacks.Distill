// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// What the owner asked in one turn. The string form shows the length only, never the text.
/// </summary>
/// <param name="Message">The owner's message as typed</param>
/// <param name="ConfirmsPendingId">The id of the action card the owner sees, sent with every message; only a confirmation word bound
/// to the open card executes it</param>
/// <param name="Language">The language of the owner's interface (de, en, fr or it) for Distill's fixed lines</param>
public sealed record AssistantTurnRequest(string? Message, Guid? ConfirmsPendingId = null, string? Language = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Message)).Append(" length = ").Append(Message?.Length ?? 0).Append(", ");
        builder.Append(nameof(ConfirmsPendingId)).Append(" set = ").Append(ConfirmsPendingId is not null);
        return true;
    }
}
