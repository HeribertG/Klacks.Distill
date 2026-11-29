// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// One semaphore per linked-device account, process-wide. A bounded wait is measured on <paramref name="timeProvider"/>, so its limit
/// is testable with a fake clock. A cancelled or expired wait holds and releases nothing. Entries are kept for the life of the
/// process (one per account). Singleton.
/// </summary>
/// <param name="timeProvider">Measures the bounded waits</param>
public sealed class LinkedDeviceLock(TimeProvider timeProvider) : ILinkedDeviceLock
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public async Task<IDisposable> AcquireAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var semaphore = SemaphoreOf(accountId);
        await semaphore.WaitAsync(cancellationToken);
        return new LinkedDeviceLease(semaphore);
    }

    public async Task<IDisposable?> TryAcquireAsync(Guid accountId, TimeSpan wait, CancellationToken cancellationToken)
    {
        var semaphore = SemaphoreOf(accountId);
        using var limit = new CancellationTokenSource(wait, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            await semaphore.WaitAsync(linked.Token);
            return new LinkedDeviceLease(semaphore);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private SemaphoreSlim SemaphoreOf(Guid accountId) => _locks.GetOrAdd(accountId, _ => new SemaphoreSlim(1, 1));
}
