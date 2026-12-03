// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Whether the Telegram channel can carry a message right now: the owner switched it on, the channel state is ready and a token and
/// a paired chat are stored. The one rule the dispatcher, the test message and the overview share.
/// </summary>
public static class OwnerNotificationReadiness
{
    /// <param name="setting">The stored notification settings</param>
    public static bool IsReady(OwnerNotificationSetting setting) =>
        setting.TelegramEnabled
        && setting.ChannelState == OwnerNotificationChannelState.Ready
        && setting.ProtectedBotToken is not null
        && setting.ChatId is not null;
}
