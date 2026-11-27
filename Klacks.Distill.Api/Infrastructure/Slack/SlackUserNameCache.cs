// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// What <c>users.info</c> said about Slack users per account (display name and whether the user is a bot user), in memory for 24
/// hours, so a user costs one call a day. Registered as a singleton; names are display data, never logged. An expired entry is
/// removed when it is read; deleting an account drops its entries (<see cref="Forget"/>); at most
/// <see cref="SlackDefaults.MaxCachedNames"/> entries are kept, the oldest dropped first.
/// </summary>
/// <param name="timeProvider">Measures the lifetime of an entry</param>
public sealed class SlackUserNameCache(TimeProvider timeProvider) : IChatNameCache
{
    private readonly ConcurrentDictionary<(Guid AccountId, string UserId), (SlackUserInfo User, DateTimeOffset ExpiresAt)> _users = new();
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
        _users[(accountId, userId)] = (user, timeProvider.GetUtcNow().AddHours(SlackDefaults.NameCacheHours));
        if (_users.Count <= SlackDefaults.MaxCachedNames)
        {
            return;
        }

        lock (_trimGate)
        {
            var excess = _users.Count - SlackDefaults.MaxCachedNames;
            foreach (var oldest in _users.OrderBy(pair => pair.Value.ExpiresAt).Take(Math.Max(0, excess)).ToList())
            {
                _users.TryRemove(oldest);
            }
        }
    }

    public void Forget(Guid accountId)
    {
        foreach (var key in _users.Keys.Where(key => key.AccountId == accountId).ToList())
        {
            _users.TryRemove(key, out _);
        }
    }
}
