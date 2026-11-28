// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// The held lock of one Telegram account (<see cref="TelegramSessionLock"/>): disposing it releases the account's semaphore exactly once.
/// </summary>
/// <param name="semaphore">The account's semaphore, already entered</param>
internal sealed class TelegramSessionLease(SemaphoreSlim semaphore) : IDisposable
{
    private int _released;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            semaphore.Release();
        }
    }
}
