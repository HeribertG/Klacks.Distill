// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The two questions about the Telegram channel: whether the owner set it up and switched it on (<see cref="IsConfigured"/>: the
/// switch is on and a token and a paired chat are stored), and whether it can carry a message right now (<see cref="IsReady"/>: it is
/// configured and the last delivery did not find the token or the chat rejected). The dispatcher, the test message and the channel
/// share <see cref="IsReady"/>; the overview shows <see cref="IsConfigured"/> next to the channel state. <see cref="HasRecipient"/>
/// ignores the switch (a token and a paired chat are stored and the last delivery found neither rejected); the channel sends whenever
/// it holds, the dispatcher decides about the switch. <see cref="CanCarrySecurityAlert"/> is the one answer to "does a security alert
/// reach the owner": in the internet mode the switch cannot silence it, in the local mode it can.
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

    /// <param name="setting">The stored notification settings</param>
    public static bool HasRecipient(OwnerNotificationSetting setting) =>
        setting.ProtectedBotToken is not null
        && setting.ChatId is not null
        && setting.ChannelState == OwnerNotificationChannelState.Ready;

    /// <param name="setting">The stored notification settings</param>
    /// <param name="internetMode">True when the installation runs in the internet mode</param>
    public static bool CanCarrySecurityAlert(OwnerNotificationSetting setting, bool internetMode) =>
        internetMode ? HasRecipient(setting) : IsReady(setting);
}
