// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One entry of the user's Telegram chat list: the chat, the id and date of its newest message, its folder (1 = archive), how many
/// unread mentions Telegram counts in it (a hint only), and whether it is pinned. No message content. <see cref="ReadInboxMaxId"/> is
/// the id of the newest incoming message the owner has read in this chat (Telegram's <c>read_inbox_max_id</c>; 0 when unknown), and
/// <see cref="TopMessageOutgoing"/> says whether the newest message was sent by the owner (false when the answer did not carry it);
/// both serve the read state and the answered flag of chat notes (feature F37).
/// </summary>
public sealed record TelegramDialog(
    TelegramPeer Peer, int TopMessageId, DateTime TopMessageUtc, int FolderId, int UnreadMentionsCount, bool IsPinned,
    int ReadInboxMaxId = 0, bool TopMessageOutgoing = false);
