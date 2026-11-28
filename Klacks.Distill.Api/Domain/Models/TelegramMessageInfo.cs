// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One Telegram message as the mapper left it (the reader boundary, design section 6 and Amendment A): id, date, sender, whether it is
/// his own (<see cref="Outgoing"/>) or a service message, whether an entity names him (<see cref="MentionsSelf"/>), whether it replies to
/// a message, and at most the preview of its text (empty when the preview is off or the message has no text) or the label key of a
/// message without text. The full text never leaves the mapper. The string form shows the id only.
/// </summary>
public sealed record TelegramMessageInfo(
    int Id,
    DateTime DateUtc,
    long? SenderUserId,
    bool Outgoing,
    bool IsService,
    bool MentionsSelf,
    bool IsReply,
    string Preview,
    string? ContentLabel)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
