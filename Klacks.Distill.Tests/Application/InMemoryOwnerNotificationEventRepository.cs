// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The event ledger in memory for tests of the ledger rules: it keeps the rows a test hands in, records every call, and implements
/// the five calls the reconcile step uses (list open, add, resolve, delete resolved before). The dispatch calls are not supported.
/// </summary>
internal sealed class InMemoryOwnerNotificationEventRepository : IOwnerNotificationEventRepository
{
    public List<OwnerNotificationEvent> Rows { get; } = [];

    public List<string> Calls { get; } = [];

    public int AddCalls { get; private set; }

    public int ResolveCalls { get; private set; }

    public DateTime? LastDeleteCutoffUtc { get; private set; }

    public Task<IReadOnlyList<OwnerNotificationEvent>> ListOpenAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OwnerNotificationEvent>>(Rows.Where(row => row.ResolvedUtc is null).ToList());

    public Task AddAsync(IReadOnlyList<OwnerNotificationEvent> rows, CancellationToken cancellationToken)
    {
        AddCalls++;
        Calls.Add(nameof(AddAsync));
        Rows.AddRange(rows);
        return Task.CompletedTask;
    }

    public Task ResolveAsync(IReadOnlyList<Guid> ids, DateTime resolvedUtc, CancellationToken cancellationToken)
    {
        ResolveCalls++;
        Calls.Add(nameof(ResolveAsync));
        foreach (var row in Rows.Where(row => ids.Contains(row.Id) && row.ResolvedUtc is null))
        {
            row.ResolvedUtc = resolvedUtc;
        }

        return Task.CompletedTask;
    }

    public Task<int> DeleteResolvedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
    {
        LastDeleteCutoffUtc = cutoffUtc;
        return Task.FromResult(Rows.RemoveAll(row => row.ResolvedUtc is not null && row.ResolvedUtc < cutoffUtc));
    }

    public Task<OwnerNotificationReservation> ReserveDueAsync(DateTime nowUtc, int minHoursBetweenMessages, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task RevertReservationAsync(
        OwnerNotificationReservation reservation, DateTime? nextAttemptUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task SaveNextAttemptAsync(DateTime? nextAttemptUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
