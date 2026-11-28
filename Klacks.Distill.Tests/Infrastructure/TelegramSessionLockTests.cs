// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// One session is never used by two holders at once (decision D26): a second holder waits until the first releases, a cancelled wait
/// releases nothing it does not hold, a holder that throws still releases, a lease released twice releases once, and accounts do not
/// wait for each other.
/// </summary>
[TestFixture]
public class TelegramSessionLockTests
{
    [Test]
    public async Task A_second_holder_waits_until_the_first_releases()
    {
        var sessionLock = new TelegramSessionLock();
        var account = Guid.NewGuid();

        var first = await sessionLock.AcquireAsync(account, CancellationToken.None);
        var second = sessionLock.AcquireAsync(account, CancellationToken.None);
        second.IsCompleted.ShouldBeFalse();

        first.Dispose();
        using var lease = await second;
    }

    [Test]
    public async Task Two_holders_never_overlap()
    {
        var sessionLock = new TelegramSessionLock();
        var account = Guid.NewGuid();
        var inside = 0;
        var most = 0;

        async Task HoldAsync()
        {
            using var lease = await sessionLock.AcquireAsync(account, CancellationToken.None);
            var now = Interlocked.Increment(ref inside);
            InterlockedMax(ref most, now);
            await Task.Yield();
            Interlocked.Decrement(ref inside);
        }

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(HoldAsync)));

        most.ShouldBe(1);
    }

    [Test]
    public async Task A_cancelled_wait_releases_nothing_it_does_not_hold()
    {
        var sessionLock = new TelegramSessionLock();
        var account = Guid.NewGuid();
        using var cancel = new CancellationTokenSource();

        var holder = await sessionLock.AcquireAsync(account, CancellationToken.None);
        var cancelled = sessionLock.AcquireAsync(account, cancel.Token);
        await cancel.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => cancelled);

        var third = sessionLock.AcquireAsync(account, CancellationToken.None);
        third.IsCompleted.ShouldBeFalse();
        holder.Dispose();
        using var lease = await third;
    }

    [Test]
    public async Task A_holder_that_throws_still_releases()
    {
        var sessionLock = new TelegramSessionLock();
        var account = Guid.NewGuid();

        async Task FailWhileHoldingAsync()
        {
            using var lease = await sessionLock.AcquireAsync(account, CancellationToken.None);
            throw new InvalidOperationException("failed while holding the lock");
        }

        await Should.ThrowAsync<InvalidOperationException>(FailWhileHoldingAsync);

        var next = sessionLock.AcquireAsync(account, CancellationToken.None);
        next.IsCompleted.ShouldBeTrue();
        using var lease = await next;
    }

    [Test]
    public async Task A_lease_released_twice_releases_once()
    {
        var sessionLock = new TelegramSessionLock();
        var account = Guid.NewGuid();

        var first = await sessionLock.AcquireAsync(account, CancellationToken.None);
        first.Dispose();
        var second = await sessionLock.AcquireAsync(account, CancellationToken.None);
        first.Dispose();

        var third = sessionLock.AcquireAsync(account, CancellationToken.None);
        third.IsCompleted.ShouldBeFalse();
        second.Dispose();
        using var lease = await third;
    }

    [Test]
    public async Task Two_accounts_do_not_wait_for_each_other()
    {
        var sessionLock = new TelegramSessionLock();

        using var first = await sessionLock.AcquireAsync(Guid.NewGuid(), CancellationToken.None);
        var other = sessionLock.AcquireAsync(Guid.NewGuid(), CancellationToken.None);

        other.IsCompleted.ShouldBeTrue();
        using var lease = await other;
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        do
        {
            seen = Volatile.Read(ref target);
            if (seen >= value)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref target, value, seen) != seen);
    }
}
