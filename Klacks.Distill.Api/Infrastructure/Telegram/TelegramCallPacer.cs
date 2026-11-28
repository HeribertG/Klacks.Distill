// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Keeps two Telegram calls of one key (an account, or a sign-in) at least the spacing apart (decision D24). The key's next allowed
/// time is reserved under a lock before waiting, so callers of the same key line up; the wait runs outside the lock on the injected
/// clock. Singleton.
/// </summary>
/// <param name="time">Clock and timer</param>
/// <param name="spacing">Least time between two calls of one key</param>
public sealed class TelegramCallPacer(TimeProvider time, TimeSpan spacing)
{
    private readonly Dictionary<Guid, DateTimeOffset> _nextAllowed = [];
    private readonly Lock _gate = new();

    public async Task WaitTurnAsync(Guid key, CancellationToken cancellationToken)
    {
        TimeSpan wait;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            var start = _nextAllowed.TryGetValue(key, out var next) && next > now ? next : now;
            _nextAllowed[key] = start + spacing;
            wait = start - now;
        }

        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, time, cancellationToken);
        }
    }

    /// <summary>
    /// Drops the entry of a key that makes no more calls (a sign-in that ended), so the pacer does not keep one entry per sign-in.
    /// </summary>
    public void Forget(Guid key)
    {
        lock (_gate)
        {
            _nextAllowed.Remove(key);
        }
    }
}
