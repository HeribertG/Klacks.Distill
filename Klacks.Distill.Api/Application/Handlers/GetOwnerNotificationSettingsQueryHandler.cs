// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the notification settings for the web UI: whether a token is stored (never the token), the bot's public name, whether a chat
/// is paired and its last digits (never the whole number), the language, the link address (in the internet mode the fixed public
/// origin, <see cref="EffectiveLinkBaseUrl"/>), the channel state, the last send time,
/// the quiet hours as text and the time zone they follow.
/// </summary>
/// <param name="settings">Reads the single settings row</param>
/// <param name="options">Names the installation's time zone</param>
/// <param name="deployment">The deployment mode and the public origin</param>
public sealed class GetOwnerNotificationSettingsQueryHandler(
    IOwnerNotificationSettingsRepository settings, IOptions<DistillOptions> options, IOptions<DeploymentOptions> deployment)
    : IRequestHandler<GetOwnerNotificationSettingsQuery, OwnerNotificationSettingsSummary>
{
    public async Task<OwnerNotificationSettingsSummary> Handle(GetOwnerNotificationSettingsQuery request, CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        return new OwnerNotificationSettingsSummary(
            setting.TelegramEnabled,
            setting.ProtectedBotToken is not null,
            setting.BotUserName,
            setting.ChatId is not null,
            setting.PairedUtc,
            setting.ChatId is { } chatId ? ChatIdEnding.Of(chatId) : null,
            setting.Language,
            EffectiveLinkBaseUrl.Of(setting.LinkBaseUrl, deployment.Value),
            EffectiveLinkBaseUrl.IsFixed(deployment.Value),
            setting.ChannelState,
            setting.LastSentUtc,
            string.Format(CultureInfo.InvariantCulture, OwnerNotificationRules.QuietHoursFormat, OwnerNotificationRules.QuietStartHour, OwnerNotificationRules.QuietEndHour),
            options.Value.TimeZoneId);
    }
}
