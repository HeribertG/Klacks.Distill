// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Background;

/// <summary>
/// Process-wide gate backed by a semaphore with a single slot. Registered as a singleton.
/// </summary>
public sealed class PipelineRunGate : IPipelineRunGate
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public IDisposable? TryEnter() => _semaphore.Wait(0) ? new Lease(_semaphore) : null;

    public bool IsRunning => _semaphore.CurrentCount == 0;

    private sealed class Lease(SemaphoreSlim semaphore) : IDisposable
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
}
