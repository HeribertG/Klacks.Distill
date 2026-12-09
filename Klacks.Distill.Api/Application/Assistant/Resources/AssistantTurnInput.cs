// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The body of a turn request. The string form shows the length only, never the text.
/// </summary>
/// <param name="Message">The owner's message; null when the body did not carry one</param>
/// <param name="ConfirmsPendingId">The id of the action card the owner sees, sent with every message; only a confirmation word bound
/// to the open card executes it</param>
/// <param name="Language">The language of the owner's interface (de, en, fr or it) for Distill's fixed lines</param>
/// <param name="SetupHelp">True for the turn the guide sends when a setup playbook ends; such a turn never carries a confirmation</param>
public sealed record AssistantTurnInput(string? Message, Guid? ConfirmsPendingId = null, string? Language = null, bool SetupHelp = false)
{
    public AssistantTurnRequest ToRequest() => new(Message, SetupHelp ? null : ConfirmsPendingId, Language, SetupHelp);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Message)).Append(" length = ").Append(Message?.Length ?? 0).Append(", ");
        builder.Append(nameof(ConfirmsPendingId)).Append(" set = ").Append(ConfirmsPendingId is not null).Append(", ");
        builder.Append(nameof(SetupHelp)).Append(" = ").Append(SetupHelp);
        return true;
    }
}
