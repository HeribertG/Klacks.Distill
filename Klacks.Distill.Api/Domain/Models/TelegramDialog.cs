// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One entry of the user's Telegram chat list: the chat, the id and date of its newest message, its folder (1 = archive), how many
/// unread mentions Telegram counts in it (a hint only), and whether it is pinned. No message content.
/// </summary>
public sealed record TelegramDialog(
    TelegramPeer Peer, int TopMessageId, DateTime TopMessageUtc, int FolderId, int UnreadMentionsCount, bool IsPinned);
