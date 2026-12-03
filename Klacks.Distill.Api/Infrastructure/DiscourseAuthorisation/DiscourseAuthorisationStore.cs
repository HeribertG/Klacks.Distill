// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// The pending Discourse authorisations, in memory only (a restart loses them; the owner starts again). At most
/// <see cref="DiscourseDefaults.MaxPendingAuthorisations"/> take a slot; an attempt past its deadline takes none, but stays findable
/// for <see cref="DiscourseDefaults.ExpiredGracePollIntervals"/> poll intervals so that a poll can still report how it ended
/// (expired or failed). Every access first sweeps the attempts whose grace has passed and disposes their RSA keys. Removing an attempt disposes its key. A start first reserves its slot (<see cref="TryReserve"/>), so
/// concurrent starts can never exceed the limit or probe a forum beyond it, and then either commits the attempt into that slot
/// (<see cref="Commit"/>) or gives the slot back (<see cref="Release"/>). Counting, reserving, adding and sweeping happen under one
/// lock.
/// </summary>
public sealed class DiscourseAuthorisationStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, PendingDiscourseAuthorisation> _pending = [];
    private int _reserved;

    internal bool TryReserve(DateTime nowUtc)
    {
        lock (_gate)
        {
            SweepLocked(nowUtc);
            if (_pending.Values.Count(pending => nowUtc < pending.ExpiresUtc) + _reserved >= DiscourseDefaults.MaxPendingAuthorisations)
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

    internal void Commit(PendingDiscourseAuthorisation pending)
    {
        lock (_gate)
        {
            _reserved = Math.Max(0, _reserved - 1);
            _pending[pending.Id] = pending;
        }
    }

    internal PendingDiscourseAuthorisation? Get(Guid id, DateTime nowUtc)
    {
        lock (_gate)
        {
            SweepLocked(nowUtc);
            return _pending.GetValueOrDefault(id);
        }
    }

    internal bool Remove(Guid id)
    {
        PendingDiscourseAuthorisation? removed;
        lock (_gate)
        {
            _pending.Remove(id, out removed);
        }

        removed?.Dispose();
        return removed is not null;
    }

    internal void Sweep(DateTime nowUtc)
    {
        lock (_gate)
        {
            SweepLocked(nowUtc);
        }
    }

    private static DateTime GraceEndOf(PendingDiscourseAuthorisation pending) =>
        pending.ExpiresUtc.AddSeconds(pending.IntervalSeconds * DiscourseDefaults.ExpiredGracePollIntervals);

    private void SweepLocked(DateTime nowUtc)
    {
        foreach (var expired in _pending.Values.Where(pending => nowUtc > GraceEndOf(pending)).ToList())
        {
            _pending.Remove(expired.Id);
            expired.Dispose();
        }
    }
}
