// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Sends the owner the fixed test message through the dispatcher. It tells three cases apart: the channel is not ready (nothing is
/// sent), the cooldown of the test message runs (nothing is sent; the seconds to wait come from a read-only look at the gate), or
/// the message went and the delivery ended with an outcome.
/// </summary>
/// <param name="settings">Tells whether the channel is ready</param>
/// <param name="dispatcher">Delivers the test message</param>
/// <param name="testGate">Tells how long the cooldown still runs</param>
public sealed class SendTestNotificationCommandHandler(
    IOwnerNotificationSettingsRepository settings, OwnerNotificationDispatcher dispatcher, OwnerNotificationTestGate testGate)
    : IRequestHandler<SendTestNotificationCommand, SendTestNotificationResult>
{
    public async Task<SendTestNotificationResult> Handle(SendTestNotificationCommand request, CancellationToken cancellationToken)
    {
        if (!OwnerNotificationReadiness.IsReady(await settings.GetAsync(cancellationToken)))
        {
            return new SendTestNotificationResult(SendTestNotificationState.NotReady, null, null);
        }

        var delivery = await dispatcher.SendTestAsync(cancellationToken);
        if (delivery is not null)
        {
            return new SendTestNotificationResult(SendTestNotificationState.Sent, delivery.Outcome, null);
        }

        var wait = (int)Math.Ceiling(testGate.RemainingCooldown().TotalSeconds);
        return new SendTestNotificationResult(SendTestNotificationState.Cooldown, null, Math.Max(wait, 1));
    }
}
