// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// A Telegram message addressed to the owner, found in this pass, before selection: ids (with the peer key of its chat), date, sender,
/// chat label, context, the preview (empty when the account shows none) or the label key of a message without text, and whether a bot
/// sent it. The string form shows the external id only.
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
    string Preview,
    string? ContentLabel,
    bool IsFromBot)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(ExternalId)).Append(" = ").Append(ExternalId);
        return true;
    }
}
