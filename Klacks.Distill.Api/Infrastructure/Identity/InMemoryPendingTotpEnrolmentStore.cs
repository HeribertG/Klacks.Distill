// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Keeps the waiting authenticator set-ups in memory under one lock, with their count of confirming attempts (counted before the code
/// is checked, under the same lock, so parallel attempts never pass the limit). Expired set-ups are dropped on
/// every write, so the store never holds more than one set-up per active session and the one of the setup.
/// </summary>
/// <param name="time">The moment expired set-ups are dropped at</param>
public sealed class InMemoryPendingTotpEnrolmentStore(TimeProvider time) : IPendingTotpEnrolmentStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (PendingTotpEnrolment Enrolment, int Attempts)> _entries = new(StringComparer.Ordinal);

    public void Put(string key, PendingTotpEnrolment enrolment)
    {
        lock (_gate)
        {
            var now = time.GetUtcNow().UtcDateTime;
            foreach (var expired in _entries.Where(entry => entry.Value.Enrolment.ExpiresUtc <= now).Select(entry => entry.Key).ToList())
            {
                _entries.Remove(expired);
            }

            _entries[key] = (enrolment, 0);
        }
    }

    public PendingTotpEnrolment? ReserveAttempt(string key, DateTime nowUtc)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                return null;
            }

            if (entry.Enrolment.ExpiresUtc <= nowUtc || entry.Attempts >= TotpDefaults.PendingEnrolmentMaxAttempts)
            {
                _entries.Remove(key);
                return null;
            }

            _entries[key] = (entry.Enrolment, entry.Attempts + 1);
            return entry.Enrolment;
        }
    }

    public bool TryRemove(string key, PendingTotpEnrolment enrolment)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry) || !ReferenceEquals(entry.Enrolment, enrolment))
            {
                return false;
            }

            _entries.Remove(key);
            return true;
        }
    }
}
