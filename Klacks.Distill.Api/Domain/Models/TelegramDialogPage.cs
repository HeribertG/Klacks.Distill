// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One page of the chat list with the users and chats it names (by user id and by peer key); <see cref="Next"/> is null when the list
/// has no more pages.
/// </summary>
public sealed record TelegramDialogPage(
    IReadOnlyList<TelegramDialog> Dialogs,
    IReadOnlyDictionary<long, TelegramUserInfo> Users,
    IReadOnlyDictionary<string, TelegramChatInfo> Chats,
    TelegramDialogOffset? Next);
