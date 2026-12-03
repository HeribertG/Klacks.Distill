// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Asks the dispatcher to send the owner the fixed test message and returns its answer: sent (with how the delivery ended), the channel
/// is not ready, or the cooldown of the test message runs (with the seconds to wait).
/// </summary>
/// <param name="dispatcher">Decides and delivers the test message</param>
public sealed class SendTestNotificationCommandHandler(OwnerNotificationDispatcher dispatcher)
    : IRequestHandler<SendTestNotificationCommand, SendTestNotificationResult>
{
    public Task<SendTestNotificationResult> Handle(SendTestNotificationCommand request, CancellationToken cancellationToken) =>
        dispatcher.SendTestAsync(cancellationToken);
}
