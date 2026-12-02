// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IOwnerNotificationEventRepository
{
    Task<IReadOnlyList<OwnerNotificationEvent>> ListOpenAsync(CancellationToken cancellationToken);

    Task AddAsync(IReadOnlyList<OwnerNotificationEvent> rows, CancellationToken cancellationToken);

    Task ResolveAsync(IReadOnlyList<Guid> ids, DateTime resolvedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Claims the due, unreported rows of the kinds that follow the schedule and sets the last-sent time to <paramref name="nowUtc"/>, but only
    /// while the cap still allows a message at that moment (checked again under a lock on the settings row); otherwise it claims nothing.
    /// </summary>
    /// <param name="nowUtc">The current instant</param>
    /// <param name="minHoursBetweenMessages">Cap: hours between two messages</param>
    Task<OwnerNotificationReservation> ReserveDueAsync(DateTime nowUtc, int minHoursBetweenMessages, CancellationToken cancellationToken);

    /// <summary>
    /// Makes the reserved rows due again and puts the previous last-sent time back, but only while the last-sent time is still the one the
    /// reservation wrote (a newer reservation keeps its time); the next-attempt time is always saved.
    /// </summary>
    Task RevertReservationAsync(OwnerNotificationReservation reservation, DateTime? nextAttemptUtc, CancellationToken cancellationToken);

    Task SaveNextAttemptAsync(DateTime? nextAttemptUtc, CancellationToken cancellationToken);

    Task<int> DeleteResolvedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
