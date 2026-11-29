// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The per-account lock of linked devices: a second caller waits, a bounded wait gives up after its fake time, a lease releases once,
/// and accounts do not share a lock.
/// </summary>
[TestFixture]
public class LinkedDeviceLockTests
{
    private static readonly Guid Account = Guid.NewGuid();

    [Test]
    public async Task A_second_caller_waits_until_the_first_releases()
    {
        var accountLock = new LinkedDeviceLock(TimeProvider.System);
        var first = await accountLock.AcquireAsync(Account, CancellationToken.None);

        var second = accountLock.AcquireAsync(Account, CancellationToken.None);
        await Task.Delay(50);
        second.IsCompleted.ShouldBeFalse();
        first.Dispose();
        (await second.WaitAsync(TimeSpan.FromSeconds(5))).Dispose();
    }

    [Test]
    public async Task A_bounded_wait_gives_up_after_its_fake_time_and_holds_nothing()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var accountLock = new LinkedDeviceLock(clock);
        var held = await accountLock.AcquireAsync(Account, CancellationToken.None);

        var waiting = accountLock.TryAcquireAsync(Account, TimeSpan.FromSeconds(15), CancellationToken.None);
        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(clock, waiting, TimeSpan.FromSeconds(1), 30);

        (await waiting).ShouldBeNull();
        elapsed.ShouldBe(TimeSpan.FromSeconds(15));
        held.Dispose();
        (await accountLock.TryAcquireAsync(Account, TimeSpan.FromSeconds(1), CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task A_lease_releases_once_however_often_it_is_disposed()
    {
        var accountLock = new LinkedDeviceLock(TimeProvider.System);
        var lease = await accountLock.AcquireAsync(Account, CancellationToken.None);
        lease.Dispose();
        lease.Dispose();

        var one = await accountLock.AcquireAsync(Account, CancellationToken.None);
        var two = accountLock.TryAcquireAsync(Account, TimeSpan.FromMilliseconds(100), CancellationToken.None);
        (await two).ShouldBeNull();
        one.Dispose();
    }

    [Test]
    public async Task Accounts_do_not_share_a_lock()
    {
        var accountLock = new LinkedDeviceLock(TimeProvider.System);
        using var first = await accountLock.AcquireAsync(Guid.NewGuid(), CancellationToken.None);

        (await accountLock.TryAcquireAsync(Guid.NewGuid(), TimeSpan.FromMilliseconds(100), CancellationToken.None)).ShouldNotBeNull();
    }
}
