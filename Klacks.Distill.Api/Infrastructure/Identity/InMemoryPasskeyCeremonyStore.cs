// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Keeps the waiting passkey ceremonies in memory under one lock, keyed by the SHA-256 of the random id in the cookie (the id itself is
/// never kept). Expired ceremonies are dropped on every write; beyond <see cref="PasskeyDefaults.MaxPendingCeremonies"/> the oldest
/// goes, so a flood of anonymous starts can cost a waiting owner one retry but never memory. A ceremony is removed when it is taken.
/// </summary>
/// <param name="time">The moment expired ceremonies are dropped at</param>
public sealed class InMemoryPasskeyCeremonyStore(TimeProvider time) : IPasskeyCeremonyStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, PendingPasskeyCeremony> _entries = new(StringComparer.Ordinal);

    public string Begin(PendingPasskeyCeremony ceremony)
    {
        var id = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(PasskeyDefaults.ChallengeBytes));
        lock (_gate)
        {
            var now = time.GetUtcNow().UtcDateTime;
            foreach (var expired in _entries.Where(entry => entry.Value.ExpiresUtc <= now).Select(entry => entry.Key).ToList())
            {
                _entries.Remove(expired);
            }

            while (_entries.Count >= PasskeyDefaults.MaxPendingCeremonies)
            {
                _entries.Remove(_entries.MinBy(entry => entry.Value.ExpiresUtc).Key);
            }

            _entries[OwnerSessionTokens.Hash(id)] = ceremony;
        }

        return id;
    }

    public PendingPasskeyCeremony? Take(string? ceremonyId, DateTime nowUtc)
    {
        if (string.IsNullOrEmpty(ceremonyId))
        {
            return null;
        }

        lock (_gate)
        {
            return _entries.Remove(OwnerSessionTokens.Hash(ceremonyId), out var ceremony) && ceremony.ExpiresUtc > nowUtc ? ceremony : null;
        }
    }
}
