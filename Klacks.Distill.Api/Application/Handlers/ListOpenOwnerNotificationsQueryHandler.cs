// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads what the owner is told about right now: the open situations that are due, grouped by kind (count, oldest due time, whether
/// a message already named all of them), the channel state, whether Telegram is set up and on, whether the quiet hours run, and the
/// earliest time the schedule lets a message go (null when it may go now). No key, id or name leaves this handler.
/// </summary>
/// <param name="events">Lists the open situations</param>
/// <param name="settings">Reads the channel state and the dispatch times</param>
/// <param name="clock">Names now in UTC and on the installation's wall clock</param>
public sealed class ListOpenOwnerNotificationsQueryHandler(
    IOwnerNotificationEventRepository events, IOwnerNotificationSettingsRepository settings, IDistillClock clock)
    : IRequestHandler<ListOpenOwnerNotificationsQuery, OwnerNotificationOverview>
{
    public async Task<OwnerNotificationOverview> Handle(ListOpenOwnerNotificationsQuery request, CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;
        var localNow = clock.LocalNow;
        var setting = await settings.GetAsync(cancellationToken);
        var groups = (await events.ListOpenAsync(cancellationToken))
            .Where(row => row.DueUtc <= nowUtc)
            .GroupBy(row => row.Kind)
            .OrderBy(group => group.Key)
            .Select(group => new OwnerNotificationGroup(
                group.Key, group.Count(), group.Min(row => row.DueUtc), group.All(row => row.ReportedUtc is not null)))
            .ToList();

        return new OwnerNotificationOverview(
            groups,
            setting.ChannelState,
            setting.TelegramEnabled && setting.ProtectedBotToken is not null && setting.ChatId is not null,
            OwnerNotificationSchedule.IsQuiet(TimeOnly.FromDateTime(localNow), OwnerNotificationRules.QuietStartHour, OwnerNotificationRules.QuietEndHour),
            OwnerNotificationSchedule.NextAllowedUtc(
                nowUtc,
                localNow,
                setting.LastSentUtc,
                setting.NextAttemptUtc,
                OwnerNotificationRules.QuietStartHour,
                OwnerNotificationRules.QuietEndHour,
                OwnerNotificationRules.MinHoursBetweenMessages));
    }
}
