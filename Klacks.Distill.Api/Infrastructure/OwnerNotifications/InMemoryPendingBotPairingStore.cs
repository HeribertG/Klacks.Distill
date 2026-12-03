// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// Keeps the one pairing in progress in memory (register it as a singleton). A new pairing replaces the old one; a read of the bot's
/// messages records its result only while its pairing is still the current one; one read may run at a time.
/// </summary>
public sealed class InMemoryPendingBotPairingStore : IPendingBotPairingStore
{
    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _readGate = new(1, 1);
    private PendingBotPairing? _current;

    public PendingBotPairing Start(string code, DateTime startedUtc, DateTime expiresUtc)
    {
        var pairing = new PendingBotPairing(code, startedUtc, expiresUtc, 0, null);
        lock (_lock)
        {
            _current = pairing;
        }

        return pairing;
    }

    public PendingBotPairing? Find()
    {
        lock (_lock)
        {
            return _current;
        }
    }

    public IDisposable? TryBeginRead() => _readGate.Wait(0) ? new Lease(_readGate) : null;

    public void RecordRead(PendingBotPairing read, long nextOffset, BotPairingCandidate? candidate)
    {
        lock (_lock)
        {
            if (ReferenceEquals(_current, read))
            {
                _current = read with { Offset = nextOffset, Candidate = candidate ?? read.Candidate };
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _current = null;
        }
    }

    private sealed class Lease(SemaphoreSlim gate) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                gate.Release();
            }
        }
    }
}
