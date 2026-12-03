// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// Lets one call of a token run at a time: the pseudonym map of a token is not thread-safe, so every use of it (the masking session of
/// a call, the restore of its arguments, the masking of its result, a rotation) happens while the call holds the lease of its token. A
/// second call of the same token waits for the lease up to <see cref="McpCallLimits.GateWait"/> and then gets none; a call of another
/// token never waits. An entry exists only while a call holds or waits for its lease: it is counted under a lock and removed when the
/// count reaches zero, so a waiter and a newcomer can never end up on two different semaphores of the same token.
/// </summary>
/// <param name="limits">How long a second call waits</param>
public sealed class McpTokenCallGate(McpCallLimits limits)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Entry> _entries = [];

    internal int EntryCount
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>Waits for the lease of the token; null when it did not become free in time.</summary>
    /// <param name="tokenId">The id of the calling token</param>
    /// <param name="cancellationToken">Ends the wait when the caller gives up</param>
    public async Task<IDisposable?> EnterAsync(Guid tokenId, CancellationToken cancellationToken)
    {
        Entry entry;
        lock (_gate)
        {
            if (!_entries.TryGetValue(tokenId, out entry!))
            {
                entry = new Entry();
                _entries[tokenId] = entry;
            }

            entry.Users++;
        }

        bool entered;
        try
        {
            entered = await entry.Semaphore.WaitAsync(limits.GateWait, cancellationToken);
        }
        catch
        {
            Leave(tokenId, entry);
            throw;
        }

        if (!entered)
        {
            Leave(tokenId, entry);
            return null;
        }

        return new Lease(this, tokenId, entry);
    }

    private void Leave(Guid tokenId, Entry entry)
    {
        lock (_gate)
        {
            entry.Users--;
            if (entry.Users == 0)
            {
                _entries.Remove(tokenId);
            }
        }
    }

    private sealed class Entry
    {
        internal SemaphoreSlim Semaphore { get; } = new(1, 1);

        internal int Users { get; set; }
    }

    private sealed class Lease(McpTokenCallGate gate, Guid tokenId, Entry entry) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) != 0)
            {
                return;
            }

            entry.Semaphore.Release();
            gate.Leave(tokenId, entry);
        }
    }
}
