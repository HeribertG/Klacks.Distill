// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// What <c>users.info</c> said about Slack users per account (display name and whether the user is a bot user), in memory for 24
/// hours, so a user costs one call a day. Registered as a singleton; names are display data, never logged. An expired entry is
/// removed when it is read; deleting an account drops its entries (<see cref="Forget"/>); at most
/// <see cref="SlackDefaults.MaxCachedNames"/> entries are kept, the oldest dropped first. It also keeps the users whose
/// <c>is_bot</c> a message held back by the reader is waiting for (<see cref="HoldBack"/>), with the number of passes in which that
/// user's own lookup failed; such a user is listed for a lookup at the start of the next pass (<see cref="WaitingUsers"/>, fewest
/// failures first) until an answer is stored, the failures reach <see cref="SlackDefaults.MaxBotCheckFailures"/>, or 24 hours pass
/// without the user being held back again. The same bound on the number of entries applies.
/// </summary>
/// <param name="timeProvider">Measures the lifetime of an entry</param>
public sealed class SlackUserNameCache(TimeProvider timeProvider) : IChatNameCache
{
    private readonly ConcurrentDictionary<(Guid AccountId, string UserId), (SlackUserInfo User, DateTimeOffset ExpiresAt)> _users = new();
    private readonly ConcurrentDictionary<(Guid AccountId, string UserId), (int Failures, DateTimeOffset ExpiresAt)> _waiting = new();
    private readonly Lock _trimGate = new();

    internal int Count => _users.Count;

    public SlackUserInfo? TryGet(Guid accountId, string userId)
    {
        var key = (accountId, userId);
        if (!_users.TryGetValue(key, out var entry))
        {
            return null;
        }

        if (entry.ExpiresAt > timeProvider.GetUtcNow())
        {
            return entry.User;
        }

        _users.TryRemove(new KeyValuePair<(Guid, string), (SlackUserInfo, DateTimeOffset)>(key, entry));
        return null;
    }

    public void Store(Guid accountId, string userId, SlackUserInfo user)
    {
        _waiting.TryRemove((accountId, userId), out _);
        _users[(accountId, userId)] = (user, ExpiresAt());
        Trim(_users, entry => entry.ExpiresAt);
    }

    /// <summary>
    /// Notes that a message of this user is held back because its <c>is_bot</c> is not known.
    /// </summary>
    /// <param name="accountId">The Slack account</param>
    /// <param name="userId">The user whose answer is awaited</param>
    /// <param name="lookupFailed">True when this user's own lookup was made in this pass and failed</param>
    /// <returns>The number of passes in which this user's own lookup failed, this one included</returns>
    internal int HoldBack(Guid accountId, string userId, bool lookupFailed)
    {
        var entry = _waiting.AddOrUpdate(
            (accountId, userId),
            _ => (lookupFailed ? 1 : 0, ExpiresAt()),
            (_, current) => (current.Failures + (lookupFailed ? 1 : 0), ExpiresAt()));
        Trim(_waiting, entry => entry.ExpiresAt);
        return entry.Failures;
    }

    /// <summary>
    /// The users of an account whose answer a held-back message is waiting for and whose lookups have not failed too often, fewest
    /// failures first, then by user id; expired entries are removed.
    /// </summary>
    /// <param name="accountId">The Slack account</param>
    internal IReadOnlyList<string> WaitingUsers(Guid accountId)
    {
        var now = timeProvider.GetUtcNow();
        var waiting = new List<(string UserId, int Failures)>();
        foreach (var (key, entry) in _waiting.Where(pair => pair.Key.AccountId == accountId).ToList())
        {
            if (entry.ExpiresAt <= now)
            {
                _waiting.TryRemove(key, out _);
                continue;
            }

            if (entry.Failures < SlackDefaults.MaxBotCheckFailures)
            {
                waiting.Add((key.UserId, entry.Failures));
            }
        }

        return waiting
            .OrderBy(user => user.Failures)
            .ThenBy(user => user.UserId, StringComparer.Ordinal)
            .Select(user => user.UserId)
            .ToList();
    }

    public void Forget(Guid accountId)
    {
        foreach (var key in _users.Keys.Where(key => key.AccountId == accountId).ToList())
        {
            _users.TryRemove(key, out _);
        }

        foreach (var key in _waiting.Keys.Where(key => key.AccountId == accountId).ToList())
        {
            _waiting.TryRemove(key, out _);
        }
    }

    private DateTimeOffset ExpiresAt() => timeProvider.GetUtcNow().AddHours(SlackDefaults.NameCacheHours);

    private void Trim<TValue>(
        ConcurrentDictionary<(Guid AccountId, string UserId), TValue> entries, Func<TValue, DateTimeOffset> expiresAt)
    {
        if (entries.Count <= SlackDefaults.MaxCachedNames)
        {
            return;
        }

        lock (_trimGate)
        {
            var excess = entries.Count - SlackDefaults.MaxCachedNames;
            foreach (var oldest in entries.OrderBy(pair => expiresAt(pair.Value)).Take(Math.Max(0, excess)).ToList())
            {
                entries.TryRemove(oldest);
            }
        }
    }
}
