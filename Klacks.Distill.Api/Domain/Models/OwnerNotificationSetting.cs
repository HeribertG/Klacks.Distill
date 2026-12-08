// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>owner_notification_setting</c> (<see cref="SingleRowIds.OwnerNotificationSetting"/>): whether the owner wants
/// the Telegram channel, the encrypted bot token and bot name, the paired chat, the message language, the channel
/// state and the two dispatch times. <c>LinkBaseUrl</c> is a leftover column that is neither read nor written any more (the address of
/// a link comes from the deployment). No row means the defaults. The string form names the type and the channel state only, so a log
/// line or an exception that prints it never shows the token or the chat id.
/// </summary>
public class OwnerNotificationSetting
{
    public int Id { get; set; }

    public bool TelegramEnabled { get; set; }

    [MaxLength(FieldLimits.SecretLength)]
    public string? ProtectedBotToken { get; set; }

    [MaxLength(FieldLimits.BotUserNameLength)]
    public string? BotUserName { get; set; }

    public long? ChatId { get; set; }

    public DateTime? PairedUtc { get; set; }

    [MaxLength(FieldLimits.NotificationLanguageLength)]
    public string Language { get; set; } = OwnerNotificationLanguages.Default;

    [MaxLength(FieldLimits.LinkBaseUrlLength)]
    public string? LinkBaseUrl { get; set; }

    public OwnerNotificationChannelState ChannelState { get; set; }

    public DateTime? LastSentUtc { get; set; }

    public DateTime? NextAttemptUtc { get; set; }

    public DateTime UpdatedUtc { get; set; }

    public override string ToString() => $"{nameof(OwnerNotificationSetting)} {ChannelState}";
}
