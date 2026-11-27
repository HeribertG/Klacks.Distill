// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Display names of Slack users per account, in memory for 24 hours, so a name costs one <c>users.info</c> call a day. Registered as a
/// singleton; names are display data, never logged. An expired entry is removed when it is read; deleting an account drops its names
/// (<see cref="Forget"/>); at most <see cref="SlackDefaults.MaxCachedNames"/> entries are kept, the oldest dropped first.
/// </summary>
/// <param name="timeProvider">Measures the lifetime of an entry</param>
public sealed class SlackUserNameCache(TimeProvider timeProvider) : IChatNameCache
{
    private readonly ConcurrentDictionary<(Guid AccountId, string UserId), (string Name, DateTimeOffset ExpiresAt)> _names = new();
    private readonly Lock _trimGate = new();

    internal int Count => _names.Count;

    public string? TryGet(Guid accountId, string userId)
    {
        var key = (accountId, userId);
        if (!_names.TryGetValue(key, out var entry))
        {
            return null;
        }

        if (entry.ExpiresAt > timeProvider.GetUtcNow())
        {
            return entry.Name;
        }

        _names.TryRemove(new KeyValuePair<(Guid, string), (string, DateTimeOffset)>(key, entry));
        return null;
    }

    public void Store(Guid accountId, string userId, string name)
    {
        _names[(accountId, userId)] = (name, timeProvider.GetUtcNow().AddHours(SlackDefaults.NameCacheHours));
        if (_names.Count <= SlackDefaults.MaxCachedNames)
        {
            return;
        }

        lock (_trimGate)
        {
            var excess = _names.Count - SlackDefaults.MaxCachedNames;
            foreach (var oldest in _names.OrderBy(pair => pair.Value.ExpiresAt).Take(Math.Max(0, excess)).ToList())
            {
                _names.TryRemove(oldest);
            }
        }
    }

    public void Forget(Guid accountId)
    {
        foreach (var key in _names.Keys.Where(key => key.AccountId == accountId).ToList())
        {
            _names.TryRemove(key, out _);
        }
    }
}
