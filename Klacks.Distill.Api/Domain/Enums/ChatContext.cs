// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Where a chat message reached the owner. <see cref="Reply"/> is a reply to one of his own messages in a group (Telegram); Slack has
/// no such context. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum ChatContext
{
    DirectMessage = 0,
    GroupMessage = 1,
    ThreadReply = 2,
    Mention = 3,
    Reply = 4,
}
