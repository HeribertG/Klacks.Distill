// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The one way a message reaches the owner. It takes no recipient: the implementation reads the bot and the paired chat from the
/// stored settings itself, so nothing a caller passes can change who gets the message.
/// </summary>
public interface IOwnerNotificationChannel
{
    Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken);
}
