// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The position of one Slack conversation, followed thread or search of a source account. <see cref="LastTs"/> is the newest Slack
/// timestamp handled, kept as Slack's exact string and compared as a decimal number. A search cursor has an empty conversation id;
/// only a thread cursor has a <see cref="ThreadTs"/> and a <see cref="FollowUntilUtc"/>. <see cref="ConversationLabel"/> is display
/// data (a channel name, a partner's name or the group label), never message text.
/// </summary>
public class ChatCursor
{
    public Guid Id { get; set; }

    public Guid SourceAccountId { get; set; }

    public ChatCursorKind CursorKind { get; set; }

    [MaxLength(FieldLimits.ChatIdLength)]
    public string ConversationId { get; set; } = string.Empty;

    [MaxLength(FieldLimits.ChatIdLength)]
    public string ThreadTs { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string ConversationLabel { get; set; } = string.Empty;

    [MaxLength(FieldLimits.ChatIdLength)]
    public string? LastTs { get; set; }

    public DateTime? LastActivityUtc { get; set; }

    public DateTime? LastPolledUtc { get; set; }

    public DateTime? FollowUntilUtc { get; set; }
}
