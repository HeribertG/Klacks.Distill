// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The result of list_owner_notifications: the due, open situations by kind, whether the Telegram channel is set up and what its last
/// delivery found out, whether the quiet hours run now, the earliest time the schedule lets a message go (null when it may go now),
/// and the two fixed numbers the owner may ask about. No id, key, name, token or chat id.
/// </summary>
/// <param name="Groups">The due, open situations by kind</param>
/// <param name="TelegramConfigured">True when the switch is on and a token and a paired chat are stored</param>
/// <param name="ChannelState">What the last delivery found out about the channel</param>
/// <param name="QuietNow">True while the quiet hours run</param>
/// <param name="NextAllowedUtc">The earliest time the schedule lets a message go; null when it may go now</param>
/// <param name="FetchFailureHours">The least number of hours a failing fetch must last before it is reported</param>
/// <param name="QuietHours">The quiet hours in the installation's local time</param>
public sealed record AssistantOwnerNotificationsResult(
    IReadOnlyList<AssistantOwnerNotificationGroup> Groups,
    bool TelegramConfigured,
    OwnerNotificationChannelState ChannelState,
    bool QuietNow,
    DateTime? NextAllowedUtc,
    int FetchFailureHours,
    string QuietHours);
