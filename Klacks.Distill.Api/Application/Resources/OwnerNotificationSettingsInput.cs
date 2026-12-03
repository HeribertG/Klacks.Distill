// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The owner's change of the notification settings. Every field replaces the stored value, except the bot token: left out (null) it
/// keeps the stored token, an empty string removes the bot (and with it the paired chat), and any other value is a new token that
/// is checked with the bot service before it is stored. The string form names the type only, so the token never reaches a log.
/// </summary>
/// <param name="TelegramEnabled">Whether messages go out over Telegram at all</param>
/// <param name="Language">One of the four message languages</param>
/// <param name="LinkBaseUrl">The owner's address of Distill for the link in a message, or null for no link</param>
/// <param name="BotToken">The bot token: null keeps, empty removes, otherwise a new token</param>
public sealed class OwnerNotificationSettingsInput
{
    [Required]
    public bool? TelegramEnabled { get; set; }

    [Required]
    [MaxLength(FieldLimits.NotificationLanguageLength)]
    public string? Language { get; set; }

    [MaxLength(FieldLimits.LinkBaseUrlLength)]
    public string? LinkBaseUrl { get; set; }

    [MaxLength(FieldLimits.SecretInputLength)]
    public string? BotToken { get; set; }

    public override string ToString() => nameof(OwnerNotificationSettingsInput);
}
