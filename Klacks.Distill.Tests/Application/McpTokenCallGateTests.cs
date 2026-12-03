// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Mcp;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The call gate lets one call of a token run at a time, which the token's pseudonym map relies on: many parallel callers of one token
/// never overlap in the gated region; a second caller gets no lease after the wait; another token is never blocked; a caller that gives
/// up leaves no entry behind; idle entries are removed; and a waiter and a newcomer can never run together after the entry of the
/// token was removed and made again.
/// </summary>
[TestFixture]
public class McpTokenCallGateTests
{
    private static readonly TimeSpan ShortWait = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan LongWait = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(20);

    private const int ParallelCallers = 40;
    private const int Rounds = 25;

    [Test]
    public async Task Many_parallel_callers_of_one_token_never_run_together()
    {
        var gate = new McpTokenCallGate(new McpCallLimits(LongWait, LongWait));
        var tokenId = Guid.NewGuid();
        var inside = 0;
        var highest = 0;
        var entered = 0;

        await Task.WhenAll(Enumerable.Range(0, ParallelCallers).Select(_ => Task.Run(async () =>
        {
            using var lease = await gate.EnterAsync(tokenId, CancellationToken.None);
            lease.ShouldNotBeNull();
            var now = Interlocked.Increment(ref inside);
            InterlockedMax(ref highest, now);
            await Task.Delay(Settle);
            Interlocked.Increment(ref entered);
            Interlocked.Decrement(ref inside);
        })));

        highest.ShouldBe(1);
        entered.ShouldBe(ParallelCallers);
        gate.EntryCount.ShouldBe(0);
    }

    [Test]
    public async Task Callers_that_arrive_while_the_entry_is_removed_and_made_again_never_overlap()
    {
        var gate = new McpTokenCallGate(new McpCallLimits(LongWait, LongWait));
        var tokenId = Guid.NewGuid();
        var inside = 0;
        var highest = 0;

        for (var round = 0; round < Rounds; round++)
        {
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                using var lease = await gate.EnterAsync(tokenId, CancellationToken.None);
                var now = Interlocked.Increment(ref inside);
                InterlockedMax(ref highest, now);
                await Task.Yield();
                Interlocked.Decrement(ref inside);
            })));
        }

        highest.ShouldBe(1);
        gate.EntryCount.ShouldBe(0);
    }

    [Test]
    public async Task A_second_caller_of_the_same_token_waits_and_then_gets_no_lease()
    {
        var gate = new McpTokenCallGate(new McpCallLimits(ShortWait, LongWait));
        var tokenId = Guid.NewGuid();
        using var first = await gate.EnterAsync(tokenId, CancellationToken.None);

        var second = await gate.EnterAsync(tokenId, CancellationToken.None);

        first.ShouldNotBeNull();
        second.ShouldBeNull();
        gate.EntryCount.ShouldBe(1);
    }

    [Test]
    public async Task A_second_caller_gets_the_lease_when_the_first_lets_go_within_the_wait()
    {
        var gate = new McpTokenCallGate(new McpCallLimits(LongWait, LongWait));
        var tokenId = Guid.NewGuid();
        var first = await gate.EnterAsync(tokenId, CancellationToken.None);

        var waiting = gate.EnterAsync(tokenId, CancellationToken.None);
        await Task.Delay(Settle);
        waiting.IsCompleted.ShouldBeFalse();
        first!.Dispose();

        using var second = await waiting.WaitAsync(LongWait);
        second.ShouldNotBeNull();
    }

    [Test]
    public async Task Another_token_is_never_blocked()
    {
        var gate = new McpTokenCallGate(new McpCallLimits(ShortWait, LongWait));
        using var first = await gate.EnterAsync(Guid.NewGuid(), CancellationToken.None);

        using var other = await gate.EnterAsync(Guid.NewGuid(), CancellationToken.None);

        other.ShouldNotBeNull();
    }

    [Test]
    public async Task Letting_go_twice_frees_the_lease_only_once()
    {
        var gate = new McpTokenCallGate(new McpCallLimits(ShortWait, LongWait));
        var tokenId = Guid.NewGuid();
        var first = await gate.EnterAsync(tokenId, CancellationToken.None);
        first!.Dispose();
        using var second = await gate.EnterAsync(tokenId, CancellationToken.None);

        first.Dispose();
        var third = await gate.EnterAsync(tokenId, CancellationToken.None);

        second.ShouldNotBeNull();
        third.ShouldBeNull();
    }

    [Test]
    public async Task A_caller_that_gives_up_leaves_no_entry_behind_and_does_not_block_the_next()
    {
        var gate = new McpTokenCallGate(new McpCallLimits(LongWait, LongWait));
        var tokenId = Guid.NewGuid();
        var holder = await gate.EnterAsync(tokenId, CancellationToken.None);
        using var giveUp = new CancellationTokenSource();

        var waiting = gate.EnterAsync(tokenId, giveUp.Token);
        await giveUp.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(waiting);
        holder!.Dispose();

        gate.EntryCount.ShouldBe(0);
        using var next = await gate.EnterAsync(tokenId, CancellationToken.None);
        next.ShouldNotBeNull();
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        do
        {
            seen = Volatile.Read(ref target);
        }
        while (value > seen && Interlocked.CompareExchange(ref target, value, seen) != seen);
    }
}
