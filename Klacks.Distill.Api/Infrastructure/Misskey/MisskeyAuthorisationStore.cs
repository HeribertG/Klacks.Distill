// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The pending Misskey authorisations, in memory only (a restart loses them; the owner starts again). At most
/// <see cref="MisskeyDefaults.MaxPendingAuthorisations"/> are held; every access first sweeps the attempts whose deadline has passed.
/// A start first reserves its slot (<see cref="TryReserve"/>), so concurrent starts can never exceed the limit or probe a server
/// beyond it, and then either commits the attempt into that slot (<see cref="Commit"/>) or gives the slot back
/// (<see cref="Release"/>). Counting, reserving, adding and sweeping happen under one lock.
/// </summary>
public sealed class MisskeyAuthorisationStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, PendingMisskeyAuthorisation> _pending = [];
    private int _reserved;

    internal bool TryReserve(DateTime nowUtc)
    {
        lock (_gate)
        {
            SweepLocked(nowUtc);
            if (_pending.Count + _reserved >= MisskeyDefaults.MaxPendingAuthorisations)
            {
                return false;
            }

            _reserved++;
            return true;
        }
    }

    internal void Release()
    {
        lock (_gate)
        {
            _reserved = Math.Max(0, _reserved - 1);
        }
    }

    internal void Commit(PendingMisskeyAuthorisation pending)
    {
        lock (_gate)
        {
            _reserved = Math.Max(0, _reserved - 1);
            _pending[pending.Id] = pending;
        }
    }

    internal PendingMisskeyAuthorisation? Get(Guid id, DateTime nowUtc)
    {
        lock (_gate)
        {
            SweepLocked(nowUtc);
            return _pending.GetValueOrDefault(id);
        }
    }

    internal bool Remove(Guid id)
    {
        lock (_gate)
        {
            return _pending.Remove(id);
        }
    }

    private void SweepLocked(DateTime nowUtc)
    {
        foreach (var expired in _pending.Values.Where(pending => nowUtc > pending.ExpiresUtc).ToList())
        {
            _pending.Remove(expired.Id);
        }
    }
}
