// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What a dispatch claimed before it delivers: the rows now marked as reported and the time the previous message was sent, which a
/// revert puts back. A reservation without rows claimed nothing.
/// </summary>
/// <param name="Rows">The event rows marked as reported by this reservation</param>
/// <param name="PreviousLastSentUtc">The last-sent time before the reservation, null when no message had been sent</param>
public sealed record OwnerNotificationReservation(IReadOnlyList<OwnerNotificationEvent> Rows, DateTime? PreviousLastSentUtc)
{
    public static OwnerNotificationReservation Empty { get; } = new([], null);
}
