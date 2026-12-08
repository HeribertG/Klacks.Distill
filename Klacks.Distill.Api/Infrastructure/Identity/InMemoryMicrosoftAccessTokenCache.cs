// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Process-wide access-token cache and per-account refresh lock behind one gate. Registered as a singleton. Each lock is a
/// <see cref="SemaphoreSlim"/> with one slot, counted by its users (holder and waiters) and removed with the last of them, so the
/// number of locks never exceeds the number of accounts being resolved.
/// </summary>
/// <param name="timeProvider">Clock for the token lifetimes, replaceable in tests</param>
public sealed class InMemoryMicrosoftAccessTokenCache(TimeProvider timeProvider) : IMicrosoftAccessTokenCache
{
    private static readonly TimeSpan SafetyMargin = TimeSpan.FromMinutes(MicrosoftMailboxDefaults.AccessTokenSafetyMarginMinutes);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, CachedToken> _tokens = [];
    private readonly Dictionary<Guid, AccountLock> _locks = [];

    internal int TokenCount
    {
        get
        {
            lock (_gate)
            {
                return _tokens.Count;
            }
        }
    }

    internal int LockCount
    {
        get
        {
            lock (_gate)
            {
                return _locks.Count;
            }
        }
    }

    public string? TryGet(Guid accountId)
    {
        lock (_gate)
        {
            if (!_tokens.TryGetValue(accountId, out var cached))
            {
                return null;
            }

            if (timeProvider.GetUtcNow() < cached.UsableUntil)
            {
                return cached.AccessToken;
            }

            _tokens.Remove(accountId);
            return null;
        }
    }

    public void Store(Guid accountId, string accessToken, int? expiresInSeconds)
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

            _tokens[accountId] = new CachedToken(accessToken, usableUntil);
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

    public async Task<IDisposable> LockAsync(Guid accountId, CancellationToken cancellationToken)
    {
        AccountLock accountLock;
        lock (_gate)
        {
            if (!_locks.TryGetValue(accountId, out var existing))
            {
                existing = new AccountLock();
                _locks[accountId] = existing;
            }

            existing.Users++;
            accountLock = existing;
        }

        try
        {
            await accountLock.Semaphore.WaitAsync(cancellationToken);
        }
        catch
        {
            Leave(accountId, accountLock);
            throw;
        }

        return new Lease(this, accountId, accountLock);
    }

    private void Leave(Guid accountId, AccountLock accountLock)
    {
        lock (_gate)
        {
            accountLock.Users--;
            if (accountLock.Users == 0)
            {
                _locks.Remove(accountId);
                accountLock.Semaphore.Dispose();
            }
        }
    }

    private sealed class CachedToken(string accessToken, DateTimeOffset usableUntil)
    {
        internal string AccessToken { get; } = accessToken;

        internal DateTimeOffset UsableUntil { get; } = usableUntil;
    }

    private sealed class AccountLock
    {
        internal SemaphoreSlim Semaphore { get; } = new(1, 1);

        internal int Users { get; set; }
    }

    private sealed class Lease(InMemoryMicrosoftAccessTokenCache owner, Guid accountId, AccountLock accountLock) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                accountLock.Semaphore.Release();
                owner.Leave(accountId, accountLock);
            }
        }
    }
}
