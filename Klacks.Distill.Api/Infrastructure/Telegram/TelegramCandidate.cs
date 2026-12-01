// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// A Telegram message addressed to the owner, found in this pass, before selection: ids (with the peer key of its chat), date, sender,
/// chat label, context, the text the read mode allows (the capped body, the preview, or empty) or the label key of a message without
/// text, whether a bot sent it, and the context lines (only in a pass that reads the text). The string form shows the external id
/// only.
/// </summary>
internal sealed record TelegramCandidate(
    string ExternalId,
    string PeerKey,
    int MessageId,
    DateTime DateUtc,
    long SenderUserId,
    string SenderName,
    string ChatLabel,
    ChatContext Context,
    string Text,
    string? ContentLabel,
    bool IsFromBot,
    IReadOnlyList<ChatContextLine>? ContextLines = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(ExternalId)).Append(" = ").Append(ExternalId);
        return true;
    }
}
