// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IOwnerNotificationEventRepository
{
    Task<IReadOnlyList<OwnerNotificationEvent>> ListOpenAsync(CancellationToken cancellationToken);

    Task AddAsync(IReadOnlyList<OwnerNotificationEvent> rows, CancellationToken cancellationToken);

    Task ResolveAsync(IReadOnlyList<Guid> ids, DateTime resolvedUtc, CancellationToken cancellationToken);

    Task<OwnerNotificationReservation> ReserveDueAsync(DateTime nowUtc, CancellationToken cancellationToken);

    Task RevertReservationAsync(OwnerNotificationReservation reservation, DateTime? nextAttemptUtc, CancellationToken cancellationToken);

    Task SaveNextAttemptAsync(DateTime? nextAttemptUtc, CancellationToken cancellationToken);

    Task<int> DeleteResolvedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
