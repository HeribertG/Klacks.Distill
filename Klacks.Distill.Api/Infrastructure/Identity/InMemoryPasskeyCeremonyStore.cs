// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Keeps the waiting passkey ceremonies in memory under one lock, keyed by the SHA-256 of the random id in the cookie (the id itself is
/// never kept). Expired ceremonies are dropped on every write. Anonymous sign-in ceremonies and ceremonies of a signed-in session
/// (step-up, registration) have separate budgets (<see cref="PasskeyDefaults.MaxPendingSignInCeremonies"/>,
/// <see cref="PasskeyDefaults.MaxPendingSessionCeremonies"/>); beyond its budget the oldest of the same kind goes, so a flood of
/// anonymous starts never evicts a step-up or a registration and costs a waiting sign-in at most one retry, never memory. A ceremony
/// is removed when it is taken.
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

            var anonymous = IsAnonymous(ceremony);
            var budget = anonymous ? PasskeyDefaults.MaxPendingSignInCeremonies : PasskeyDefaults.MaxPendingSessionCeremonies;
            var sameKind = _entries.Where(entry => IsAnonymous(entry.Value) == anonymous).ToList();
            foreach (var oldest in sameKind.OrderBy(entry => entry.Value.ExpiresUtc).Take(sameKind.Count - budget + 1))
            {
                _entries.Remove(oldest.Key);
            }

            _entries[OwnerSessionTokens.Hash(id)] = ceremony;
        }

        return id;
    }

    public PendingPasskeyCeremony? TakeFor(string? ceremonyId, PasskeyCeremonyPurpose purpose, Guid? sessionId, DateTime nowUtc)
    {
        if (string.IsNullOrEmpty(ceremonyId))
        {
            return null;
        }

        lock (_gate)
        {
            return _entries.Remove(OwnerSessionTokens.Hash(ceremonyId), out var ceremony)
                && ceremony.ExpiresUtc > nowUtc
                && ceremony.Purpose == purpose
                && ceremony.SessionId == sessionId
                ? ceremony
                : null;
        }
    }

    private static bool IsAnonymous(PendingPasskeyCeremony ceremony) => ceremony.SessionId is null;
}
