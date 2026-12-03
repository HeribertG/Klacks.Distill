// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The two questions about the Telegram channel: whether the owner set it up and switched it on (<see cref="IsConfigured"/>: the
/// switch is on and a token and a paired chat are stored), and whether it can carry a message right now (<see cref="IsReady"/>: it is
/// configured and the last delivery did not find the token or the chat rejected). The dispatcher, the test message and the channel
/// share <see cref="IsReady"/>; the overview shows <see cref="IsConfigured"/> next to the channel state.
/// </summary>
public static class OwnerNotificationReadiness
{
    /// <param name="setting">The stored notification settings</param>
    public static bool IsConfigured(OwnerNotificationSetting setting) =>
        setting.TelegramEnabled
        && setting.ProtectedBotToken is not null
        && setting.ChatId is not null;

    /// <param name="setting">The stored notification settings</param>
    public static bool IsReady(OwnerNotificationSetting setting) =>
        IsConfigured(setting) && setting.ChannelState == OwnerNotificationChannelState.Ready;
}
