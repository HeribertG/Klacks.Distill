// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// A session lock that measures, on a test clock, how long each lease was held, so a test can bound the time a pass holds the session.
/// </summary>
/// <param name="inner">The lock that does the locking</param>
/// <param name="time">The clock the hold time is read from</param>
internal sealed class TimedTelegramSessionLock(ITelegramSessionLock inner, TimeProvider time) : ITelegramSessionLock
{
    internal List<TimeSpan> HeldFor { get; } = [];

    private TimeProvider Clock => time;

    public async Task<IDisposable> AcquireAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var lease = await inner.AcquireAsync(accountId, cancellationToken);
        return new TimedLease(lease, this, time.GetUtcNow());
    }

    private sealed class TimedLease(IDisposable lease, TimedTelegramSessionLock owner, DateTimeOffset acquiredAt) : IDisposable
    {
        public void Dispose()
        {
            owner.HeldFor.Add(owner.Clock.GetUtcNow() - acquiredAt);
            lease.Dispose();
        }
    }
}
