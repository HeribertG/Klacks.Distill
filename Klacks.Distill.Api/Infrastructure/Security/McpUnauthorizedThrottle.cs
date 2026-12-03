// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// In-memory counter of failed MCP sign-ins per client address: a window opens at the first failure and lasts
/// <see cref="McpDefaults.UnauthorizedWindowSeconds"/>; once it holds <see cref="McpDefaults.UnauthorizedFailuresPerWindow"/> failures,
/// every further failure in it is throttled. A window that ended counts as none and starts again at the next failure; ended windows
/// are removed at most once per <see cref="McpDefaults.ThrottlePruneIntervalSeconds"/>, so a burst of failures does not scan the counter
/// on every call. The counter holds at most <see cref="McpDefaults.MaxThrottledClients"/> addresses: a failure of a new address while it
/// is full is throttled (never an eviction, which would let a client clear its own window). Registered as a singleton; a restart clears it.
/// </summary>
/// <param name="timeProvider">Current time</param>
public sealed class McpUnauthorizedThrottle(TimeProvider timeProvider) : IMcpUnauthorizedThrottle
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(McpDefaults.UnauthorizedWindowSeconds);
    private static readonly TimeSpan PruneInterval = TimeSpan.FromSeconds(McpDefaults.ThrottlePruneIntervalSeconds);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, (DateTimeOffset Start, int Failures)> _windows = new(StringComparer.Ordinal);
    private DateTimeOffset _lastPrune = DateTimeOffset.MinValue;

    public bool RegisterFailure(string clientKey)
    {
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            PruneWhenDue(now);
            var known = _windows.TryGetValue(clientKey, out var window);
            if (!known && _windows.Count >= McpDefaults.MaxThrottledClients)
            {
                return true;
            }

            if (!known || now - window.Start >= Window)
            {
                _windows[clientKey] = (now, 1);
                return false;
            }

            if (window.Failures >= McpDefaults.UnauthorizedFailuresPerWindow)
            {
                return true;
            }

            _windows[clientKey] = (window.Start, window.Failures + 1);
            return false;
        }
    }

    public override string ToString() => $"{nameof(McpUnauthorizedThrottle)} (clients = {_windows.Count})";

    private void PruneWhenDue(DateTimeOffset now)
    {
        if (now - _lastPrune < PruneInterval)
        {
            return;
        }

        _lastPrune = now;
        foreach (var key in _windows.Where(entry => now - entry.Value.Start >= Window).Select(entry => entry.Key).ToList())
        {
            _windows.Remove(key);
        }
    }
}
