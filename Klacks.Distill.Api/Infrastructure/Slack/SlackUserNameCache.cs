// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Display names of Slack users per account, in memory for 24 hours, so a name costs one <c>users.info</c> call a day. Registered as a
/// singleton; names are display data, never logged.
/// </summary>
/// <param name="timeProvider">Measures the lifetime of an entry</param>
public sealed class SlackUserNameCache(TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<(Guid AccountId, string UserId), (string Name, DateTimeOffset ExpiresAt)> _names = new();

    public string? TryGet(Guid accountId, string userId) =>
        _names.TryGetValue((accountId, userId), out var entry) && entry.ExpiresAt > timeProvider.GetUtcNow() ? entry.Name : null;

    public void Store(Guid accountId, string userId, string name) =>
        _names[(accountId, userId)] = (name, timeProvider.GetUtcNow().AddHours(SlackDefaults.NameCacheHours));
}
