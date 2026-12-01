// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One Telegram message as the mapper left it (the reader boundary, design section 6 and Amendment A): id, date, sender, whether it is
/// his own (<see cref="Outgoing"/>) or a service message, whether an entity names him (<see cref="MentionsSelf"/>), whether it replies to
/// a message (<see cref="ReplyToId"/> names it when it sits in the same chat), and of its text only what the connection's read mode
/// allows: the capped, cleaned body (<see cref="Enums.NotificationReadMode.Text"/>, only for an account whose owner switched AI on),
/// the preview (<see cref="Enums.NotificationReadMode.Preview"/>) or nothing; a message without text carries the label key of its
/// media. The string form shows the id only.
/// </summary>
public sealed record TelegramMessageInfo(
    int Id,
    DateTime DateUtc,
    long? SenderUserId,
    bool Outgoing,
    bool IsService,
    bool MentionsSelf,
    bool IsReply,
    string Text,
    string? ContentLabel,
    int? ReplyToId = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
