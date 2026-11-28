// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// One semaphore per Telegram account, process-wide (decision D26). A cancelled wait holds and releases nothing; a lease releases
/// once, however often it is disposed. Entries are kept for the life of the process (one per account). Singleton.
/// </summary>
public sealed class TelegramSessionLock : ITelegramSessionLock
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public async Task<IDisposable> AcquireAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var semaphore = _locks.GetOrAdd(accountId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        return new TelegramSessionLease(semaphore);
    }
}
