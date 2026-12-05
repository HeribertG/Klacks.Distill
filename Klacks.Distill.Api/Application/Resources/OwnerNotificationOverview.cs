// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the owner is told about right now: the due and open situations grouped by kind, the state of the Telegram channel, whether
/// it is set up and switched on, whether a security alert would reach the owner, whether the quiet hours run now and when the schedule lets the next message go.
/// </summary>
/// <param name="Groups">The due, open situations by kind</param>
/// <param name="ChannelState">What the last delivery found out about the channel</param>
/// <param name="TelegramConfigured">True when the switch is on and a token and a paired chat are stored</param>
/// <param name="SecurityAlertsReady">True when a security alert would reach the owner now (a recipient is set up and works; in the local mode the switch is on too)</param>
/// <param name="QuietNow">True while the quiet hours run</param>
/// <param name="NextAllowedUtc">The earliest time the schedule lets a message go; null when it may go now</param>
public sealed record OwnerNotificationOverview(
    IReadOnlyList<OwnerNotificationGroup> Groups,
    OwnerNotificationChannelState ChannelState,
    bool TelegramConfigured,
    bool SecurityAlertsReady,
    bool QuietNow,
    DateTime? NextAllowedUtc);
