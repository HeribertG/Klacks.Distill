// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Two Telegram calls of one key are at least the spacing apart (decision D24); keys do not wait for each other; a cancelled wait ends
/// at once. The clock is a manual time provider, so no test waits for real.
/// </summary>
[TestFixture]
public class TelegramCallPacerTests
{
    private static readonly TimeSpan Spacing = TimeSpan.FromMilliseconds(1000);
    private static readonly DateTimeOffset Start = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task The_first_call_goes_at_once_and_the_second_waits_for_the_spacing()
    {
        var time = new ManualTimeProvider(Start);
        var pacer = new TelegramCallPacer(time, Spacing);
        var account = Guid.NewGuid();

        await pacer.WaitTurnAsync(account, CancellationToken.None);
        var second = pacer.WaitTurnAsync(account, CancellationToken.None);
        second.IsCompleted.ShouldBeFalse();
        time.Advance(Spacing - TimeSpan.FromMilliseconds(1));
        second.IsCompleted.ShouldBeFalse();
        time.Advance(TimeSpan.FromMilliseconds(1));
        await second;
    }

    [Test]
    public async Task Callers_of_one_key_line_up_one_spacing_apart()
    {
        var time = new ManualTimeProvider(Start);
        var pacer = new TelegramCallPacer(time, Spacing);
        var account = Guid.NewGuid();

        await pacer.WaitTurnAsync(account, CancellationToken.None);
        var second = pacer.WaitTurnAsync(account, CancellationToken.None);
        var third = pacer.WaitTurnAsync(account, CancellationToken.None);
        time.Advance(Spacing);
        await second;
        third.IsCompleted.ShouldBeFalse();
        time.Advance(Spacing);
        await third;
    }

    [Test]
    public async Task A_call_after_a_long_pause_goes_at_once()
    {
        var time = new ManualTimeProvider(Start);
        var pacer = new TelegramCallPacer(time, Spacing);
        var account = Guid.NewGuid();

        await pacer.WaitTurnAsync(account, CancellationToken.None);
        time.Advance(Spacing * 3);

        pacer.WaitTurnAsync(account, CancellationToken.None).IsCompleted.ShouldBeTrue();
    }

    [Test]
    public async Task Two_accounts_do_not_wait_for_each_other()
    {
        var time = new ManualTimeProvider(Start);
        var pacer = new TelegramCallPacer(time, Spacing);

        await pacer.WaitTurnAsync(Guid.NewGuid(), CancellationToken.None);
        var other = pacer.WaitTurnAsync(Guid.NewGuid(), CancellationToken.None);

        other.IsCompleted.ShouldBeTrue();
        await other;
    }

    [Test]
    public async Task A_cancelled_wait_ends_without_waiting_for_the_spacing()
    {
        var time = new ManualTimeProvider(Start);
        var pacer = new TelegramCallPacer(time, Spacing);
        var account = Guid.NewGuid();
        using var cancel = new CancellationTokenSource();

        await pacer.WaitTurnAsync(account, CancellationToken.None);
        var waiting = pacer.WaitTurnAsync(account, cancel.Token);
        await cancel.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => waiting);
    }
}
