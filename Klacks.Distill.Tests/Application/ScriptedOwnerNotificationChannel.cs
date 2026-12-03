// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The notification channel of a test: it keeps the texts it was asked to deliver and answers with what the test scripts, by
/// default a delivered message.
/// </summary>
internal sealed class ScriptedOwnerNotificationChannel : IOwnerNotificationChannel
{
    public List<string> Texts { get; } = [];

    public Func<CancellationToken, Task<OwnerNotificationDelivery>> Answer { get; set; } =
        _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null));

    public Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken)
    {
        Texts.Add(text.Value);
        return Answer(cancellationToken);
    }
}
