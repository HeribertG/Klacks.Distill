// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The held lock of one linked-device account: disposing it releases the account's semaphore exactly once.
/// </summary>
/// <param name="semaphore">The account's semaphore, already entered</param>
internal sealed class LinkedDeviceLease(SemaphoreSlim semaphore) : IDisposable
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
