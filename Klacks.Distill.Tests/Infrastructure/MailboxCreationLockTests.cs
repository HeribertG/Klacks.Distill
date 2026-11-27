// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Concurrency;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class MailboxCreationLockTests
{
    private const int TestTimeoutSeconds = 10;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(TestTimeoutSeconds);

    [Test]
    public async Task A_second_caller_waits_until_the_first_lease_is_disposed()
    {
        var creationLock = new MailboxCreationLock();
        var first = await creationLock.AcquireAsync(CancellationToken.None);

        var second = creationLock.AcquireAsync(CancellationToken.None);

        second.IsCompleted.ShouldBeFalse();
        first.Dispose();
        using var lease = await second.WaitAsync(Timeout);
    }

    [Test]
    public async Task Disposing_a_lease_twice_releases_the_lock_only_once()
    {
        var creationLock = new MailboxCreationLock();
        var first = await creationLock.AcquireAsync(CancellationToken.None);
        first.Dispose();
        var second = await creationLock.AcquireAsync(CancellationToken.None);

        first.Dispose();
        var third = creationLock.AcquireAsync(CancellationToken.None);

        third.IsCompleted.ShouldBeFalse();
        second.Dispose();
        using var lease = await third.WaitAsync(Timeout);
    }

    [Test]
    public async Task A_cancelled_wait_throws_and_leaves_the_lock_usable()
    {
        var creationLock = new MailboxCreationLock();
        var holder = await creationLock.AcquireAsync(CancellationToken.None);
        using var source = new CancellationTokenSource();
        var waiting = creationLock.AcquireAsync(source.Token);

        await source.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(waiting);
        holder.Dispose();
        using var lease = await creationLock.AcquireAsync(CancellationToken.None).WaitAsync(Timeout);
    }

    [Test]
    public async Task An_already_cancelled_token_never_takes_the_lock()
    {
        var creationLock = new MailboxCreationLock();
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(creationLock.AcquireAsync(source.Token));

        using var lease = await creationLock.AcquireAsync(CancellationToken.None).WaitAsync(Timeout);
    }
}
