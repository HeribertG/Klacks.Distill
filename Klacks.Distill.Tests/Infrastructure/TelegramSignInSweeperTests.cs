// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The periodic sweep of abandoned Telegram sign-ins: on the injected clock, without any new start, an expired sign-in is gone and its
/// connection disposed after one interval, and the sweeper stops cleanly with the application.
/// </summary>
[TestFixture]
public class TelegramSignInSweeperTests
{
    private const int FailureGuardSeconds = 10;
    private static readonly DateTimeOffset Start = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task An_abandoned_sign_in_is_swept_after_one_interval_without_a_new_start()
    {
        var world = new FakeTelegram();
        var time = new ManualTimeProvider(Start);
        await using var store = new InMemoryPendingTelegramSignInStore(
            time, new TelegramCallPacer(time, TimeSpan.FromMilliseconds(TelegramDefaults.MinCallSpacingMilliseconds)));
        var abandoned = await AddAsync(store, world, Start.UtcDateTime.AddSeconds(TelegramSignInRules.ExpirySweepIntervalSeconds - 1));
        using var sweeper = new TelegramSignInSweeper(store, time, NullLogger<TelegramSignInSweeper>.Instance);
        await sweeper.StartAsync(CancellationToken.None);
        world.DisposeCalls.ShouldNotContainKey(abandoned.Id);

        time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.ExpirySweepIntervalSeconds));

        (await world.FirstDispose.Task.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds))).ShouldBe(abandoned.Id);
        store.Find(abandoned.Id).ShouldBeNull();
        world.OpenConnections.ShouldBe(0);
        await sweeper.StopAsync(CancellationToken.None);
        sweeper.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
    }

    [Test]
    public async Task A_failing_sweep_is_logged_and_the_sweeper_keeps_running()
    {
        var time = new ManualTimeProvider(Start);
        var store = Substitute.For<IPendingTelegramSignInStore>();
        var swept = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.SweepExpiredAsync(Arg.Any<DateTime>()).Returns(_ =>
        {
            swept.TrySetResult();
            return Task.FromException(new InvalidOperationException());
        });
        using var sweeper = new TelegramSignInSweeper(store, time, NullLogger<TelegramSignInSweeper>.Instance);
        await sweeper.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.ExpirySweepIntervalSeconds));
        await swept.Task.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds));
        await sweeper.StopAsync(CancellationToken.None);

        sweeper.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    [Test]
    public async Task The_sweeper_stops_cleanly_and_leaves_a_live_sign_in_alone()
    {
        var world = new FakeTelegram();
        var time = new ManualTimeProvider(Start);
        await using var store = new InMemoryPendingTelegramSignInStore(
            time, new TelegramCallPacer(time, TimeSpan.FromMilliseconds(TelegramDefaults.MinCallSpacingMilliseconds)));
        var live = await AddAsync(store, world, Start.UtcDateTime.AddSeconds(TelegramDefaults.SignInLifetimeSeconds));
        using var sweeper = new TelegramSignInSweeper(store, time, NullLogger<TelegramSignInSweeper>.Instance);
        await sweeper.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.ExpirySweepIntervalSeconds));
        await sweeper.StopAsync(CancellationToken.None);

        sweeper.ExecuteTask!.IsCompleted.ShouldBeTrue();
        sweeper.ExecuteTask.IsFaulted.ShouldBeFalse();
        store.Find(live.Id).ShouldBe(live);
        world.DisposeCalls.ShouldNotContainKey(live.Id);
    }

    private static async Task<PendingTelegramSignIn> AddAsync(InMemoryPendingTelegramSignInStore store, FakeTelegram world, DateTime expiresUtc)
    {
        var id = Guid.NewGuid();
        var pending = new PendingTelegramSignIn
        {
            Id = id,
            Connection = new FakeTelegramConnectionFactory(world).Create(
                new TelegramConnectionRequest(id, 1, "h", null, TelegramConnectionPurpose.SignIn, NotificationReadMode.None, 0)),
            ExpiresUtc = expiresUtc,
        };
        await pending.Connection.ConnectAsync(CancellationToken.None);
        store.TryReserve(Start.UtcDateTime, null);
        store.AddReserved(pending);
        return pending;
    }
}
