// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The body of a turn request. The string form shows the length only, never the text.
/// </summary>
/// <param name="Message">The owner's message; null when the body did not carry one</param>
public sealed record AssistantTurnInput(string? Message)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Message)).Append(" length = ").Append(Message?.Length ?? 0);
        return true;
    }
}
