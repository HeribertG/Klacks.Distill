// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One page of the chat list with the users and chats it names (by user id and by peer key). <see cref="ReachedEnd"/> is true only
/// when Telegram said that the list has no more pages; <see cref="Next"/> is where the next page starts, null at the end and also
/// when a page that is not the end named no chat Distill can address (then the rest of the list cannot be reached in this pass).
/// </summary>
public sealed record TelegramDialogPage(
    IReadOnlyList<TelegramDialog> Dialogs,
    IReadOnlyDictionary<long, TelegramUserInfo> Users,
    IReadOnlyDictionary<string, TelegramChatInfo> Chats,
    TelegramDialogOffset? Next,
    bool ReachedEnd);
