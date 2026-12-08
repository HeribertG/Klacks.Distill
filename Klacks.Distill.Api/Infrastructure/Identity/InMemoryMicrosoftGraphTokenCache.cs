// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Process-wide cache of Graph access tokens, apart from the mailbox tokens so the two kinds never mix, with the same lifetime rule
/// (given out until the safety margin before the expiry). Token and source secret are one entry, so a read never pairs a token with
/// the secret of another sign-in. Registered as a singleton.
/// </summary>
/// <param name="timeProvider">Clock for the token lifetimes, replaceable in tests</param>
public sealed class InMemoryMicrosoftGraphTokenCache(TimeProvider timeProvider) : IMicrosoftGraphTokenCache
{
    private static readonly TimeSpan SafetyMargin = TimeSpan.FromMinutes(MicrosoftMailboxDefaults.AccessTokenSafetyMarginMinutes);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, CachedGraphToken> _tokens = [];

    public GraphTokenResolution? TryGet(Guid accountId)
    {
        lock (_gate)
        {
            if (!_tokens.TryGetValue(accountId, out var cached))
            {
                return null;
            }

            if (timeProvider.GetUtcNow() < cached.UsableUntil)
            {
                return GraphTokenResolution.Resolved(cached.AccessToken, cached.UsedProtectedSecret);
            }

            _tokens.Remove(accountId);
            return null;
        }
    }

    public void Store(Guid accountId, string accessToken, int? expiresInSeconds, string usedProtectedSecret)
    {
        if (expiresInSeconds is not { } seconds)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var usableUntil = now.AddSeconds(seconds) - SafetyMargin;
        lock (_gate)
        {
            if (usableUntil <= now)
            {
                _tokens.Remove(accountId);
                return;
            }

            _tokens[accountId] = new CachedGraphToken(accessToken, usedProtectedSecret, usableUntil);
        }
    }

    public void Forget(Guid accountId)
    {
        lock (_gate)
        {
            _tokens.Remove(accountId);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _tokens.Clear();
        }
    }

    private sealed class CachedGraphToken(string accessToken, string usedProtectedSecret, DateTimeOffset usableUntil)
    {
        internal string AccessToken { get; } = accessToken;

        internal string UsedProtectedSecret { get; } = usedProtectedSecret;

        internal DateTimeOffset UsableUntil { get; } = usableUntil;
    }
}
