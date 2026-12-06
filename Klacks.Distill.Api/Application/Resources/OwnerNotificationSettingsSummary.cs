// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The notification settings as the web UI sees them. Never the bot token and never the whole chat number: whether a token is
/// stored, the bot's public name, whether a chat is paired and its last digits only.
/// </summary>
/// <param name="TelegramEnabled">Whether messages go out over Telegram</param>
/// <param name="HasBotToken">Whether a bot token is stored</param>
/// <param name="BotUserName">The bot's public name, or null</param>
/// <param name="Paired">Whether a chat is paired</param>
/// <param name="PairedUtc">When the chat was paired, or null</param>
/// <param name="ChatIdEnding">The last digits of the paired chat, or null</param>
/// <param name="Language">The message language</param>
/// <param name="LinkBaseUrl">The address messages link with: the owner's saved one, or in the internet mode the public origin</param>
/// <param name="LinkBaseUrlFixed">True in the internet mode, where the link address is the public origin and cannot be changed</param>
/// <param name="ChannelState">What the last delivery found out about the channel</param>
/// <param name="LastSentUtc">When the last message was reserved, or null</param>
/// <param name="QuietHours">The quiet hours as text, read-only</param>
/// <param name="TimeZoneId">The installation's time zone the quiet hours follow</param>
public sealed record OwnerNotificationSettingsSummary(
    bool TelegramEnabled,
    bool HasBotToken,
    string? BotUserName,
    bool Paired,
    DateTime? PairedUtc,
    string? ChatIdEnding,
    string Language,
    string? LinkBaseUrl,
    bool LinkBaseUrlFixed,
    OwnerNotificationChannelState ChannelState,
    DateTime? LastSentUtc,
    string QuietHours,
    string TimeZoneId)
{
    public override string ToString() => nameof(OwnerNotificationSettingsSummary);
}
