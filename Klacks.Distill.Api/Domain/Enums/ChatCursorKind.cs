// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a chat cursor tracks. <see cref="DialogList"/> is the one row per Telegram account whose last activity time is the watermark of
/// the dialog-list scan. <see cref="NotificationList"/> is a row of an account whose provider keeps a paged list of notifications
/// (Mastodon: one row with an empty conversation id; Misskey: two rows, the notification row with an empty conversation id and the
/// chat row with the conversation id "chat"): its last timestamp is the newest id handled and its last activity time is that item's
/// creation time. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum ChatCursorKind
{
    Conversation = 0,
    Thread = 1,
    MentionSearch = 2,
    OwnMessageSearch = 3,
    DialogList = 4,
    NotificationList = 5,
}
