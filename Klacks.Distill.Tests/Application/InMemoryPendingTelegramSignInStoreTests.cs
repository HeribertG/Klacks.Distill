// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class InMemoryPendingTelegramSignInStoreTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset Start = new(Now);

    [Test]
    public void At_most_two_sign_ins_wait_and_a_reservation_counts()
    {
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());

        store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        store.AddReserved(Pending(new FakeTelegram(), Now.AddMinutes(10)));
        store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Full);
        store.ReleaseReservation(null);
        store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        TelegramDefaults.MaxPendingSignIns.ShouldBe(2);
    }

    [Test]
    public void An_account_with_a_reserved_or_waiting_sign_in_gets_no_second_place_until_it_ended()
    {
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var accountId = Guid.NewGuid();

        store.TryReserve(Now, accountId).ShouldBe(TelegramSignInReservation.Reserved);
        store.TryReserve(Now, accountId).ShouldBe(TelegramSignInReservation.AccountBusy);
        var renewal = Pending(new FakeTelegram(), Now.AddMinutes(10), accountId);
        store.AddReserved(renewal);
        store.TryReserve(Now, accountId).ShouldBe(TelegramSignInReservation.AccountBusy);
        store.TryReserve(Now, Guid.NewGuid()).ShouldBe(TelegramSignInReservation.Reserved);
        store.ReleaseReservation(null);

        store.Remove(renewal.Id);

        store.TryReserve(Now, accountId).ShouldBe(TelegramSignInReservation.Reserved);
        store.ReleaseReservation(accountId);
        store.TryReserve(Now, accountId).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task An_expired_sign_in_is_dropped_and_its_connection_disposed_when_a_place_is_reserved()
    {
        var world = new FakeTelegram();
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var expired = Pending(world, Now.AddMinutes(-1));
        await expired.Connection.ConnectAsync(CancellationToken.None);
        store.TryReserve(Now.AddMinutes(-20), null).ShouldBe(TelegramSignInReservation.Reserved);
        store.AddReserved(expired);

        store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);

        store.Find(expired.Id).ShouldBeNull();
        world.OpenConnections.ShouldBe(0);
        world.DisposeCalls[expired.Id].ShouldBe(1);
        expired.Gate.CurrentCount.ShouldBe(1);
    }

    [Test]
    public async Task An_expired_sign_in_whose_step_is_running_is_left_to_that_step()
    {
        var world = new FakeTelegram();
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var running = Pending(world, Now.AddMinutes(-1));
        await running.Connection.ConnectAsync(CancellationToken.None);
        store.TryReserve(Now.AddMinutes(-20), null);
        store.AddReserved(running);
        await running.Gate.WaitAsync();

        store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);

        store.Find(running.Id).ShouldBe(running);
        world.OpenConnections.ShouldBe(1);
        world.DisposeCalls.ShouldNotContainKey(running.Id);
    }

    [Test]
    public async Task Looking_up_a_sign_in_sweeps_every_expired_one_and_reports_the_requested_one_as_expired()
    {
        var world = new FakeTelegram();
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var expired = Pending(world, Now.AddMinutes(-1));
        var otherExpired = Pending(world, Now.AddMinutes(-2));
        var live = Pending(world, Now.AddMinutes(10));
        foreach (var pending in new[] { expired, otherExpired, live })
        {
            await pending.Connection.ConnectAsync(CancellationToken.None);
            store.TryReserve(Now.AddMinutes(-20), null);
            store.AddReserved(pending);
        }

        store.Find(expired.Id, Now, out var wasExpired).ShouldBeNull();

        wasExpired.ShouldBeTrue();
        world.DisposeCalls[expired.Id].ShouldBe(1);
        world.DisposeCalls[otherExpired.Id].ShouldBe(1);
        store.Find(otherExpired.Id).ShouldBeNull();
        store.Find(live.Id, Now, out var liveExpired).ShouldBe(live);
        liveExpired.ShouldBeFalse();
        store.Find(Guid.NewGuid(), Now, out var unknownExpired).ShouldBeNull();
        unknownExpired.ShouldBeFalse();
        world.OpenConnections.ShouldBe(1);
    }

    [Test]
    public async Task Looking_up_an_expired_sign_in_whose_step_is_running_returns_it_untouched()
    {
        var world = new FakeTelegram();
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var running = Pending(world, Now.AddMinutes(-1));
        await running.Connection.ConnectAsync(CancellationToken.None);
        store.TryReserve(Now.AddMinutes(-20), null);
        store.AddReserved(running);
        await running.Gate.WaitAsync();

        store.Find(running.Id, Now, out var expired).ShouldBe(running);

        expired.ShouldBeFalse();
        world.DisposeCalls.ShouldNotContainKey(running.Id);
    }

    [Test]
    public async Task The_sweep_disposes_every_expired_sign_in_and_skips_one_whose_step_is_running()
    {
        var world = new FakeTelegram();
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var expired = Pending(world, Now.AddMinutes(-1));
        var running = Pending(world, Now.AddMinutes(-1));
        foreach (var pending in new[] { expired, running })
        {
            await pending.Connection.ConnectAsync(CancellationToken.None);
            store.TryReserve(Now.AddMinutes(-20), null);
            store.AddReserved(pending);
        }

        await running.Gate.WaitAsync();

        await store.SweepExpiredAsync(Now);

        world.DisposeCalls[expired.Id].ShouldBe(1);
        expired.Gate.CurrentCount.ShouldBe(1);
        world.DisposeCalls.ShouldNotContainKey(running.Id);
        store.Find(running.Id).ShouldBe(running);
    }

    [Test]
    public void Remove_returns_the_sign_in_once()
    {
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var pending = Pending(new FakeTelegram(), Now.AddMinutes(10));
        store.TryReserve(Now, null);
        store.AddReserved(pending);

        store.Remove(pending.Id).ShouldBe(pending);
        store.Remove(pending.Id).ShouldBeNull();
    }

    [Test]
    public async Task Disposing_the_store_at_shutdown_disposes_every_held_connection()
    {
        var world = new FakeTelegram();
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var first = Pending(world, Now.AddMinutes(10));
        var second = Pending(world, Now.AddMinutes(10));
        foreach (var pending in new[] { first, second })
        {
            await pending.Connection.ConnectAsync(CancellationToken.None);
            store.TryReserve(Now, null);
            store.AddReserved(pending);
        }

        await store.DisposeAsync();

        world.OpenConnections.ShouldBe(0);
        store.Find(first.Id).ShouldBeNull();
        store.Find(second.Id).ShouldBeNull();
    }

    [Test]
    public async Task Disposing_the_store_synchronously_disposes_every_held_connection_too()
    {
        var world = new FakeTelegram();
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, NewPacer());
        var pending = Pending(world, Now.AddMinutes(10));
        await pending.Connection.ConnectAsync(CancellationToken.None);
        store.TryReserve(Now, null);
        store.AddReserved(pending);

        store.Dispose();

        world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task Shutdown_waits_for_a_running_step_so_that_the_step_logs_out_and_ends_its_sign_in_itself()
    {
        var world = new FakeTelegram();
        var store = new InMemoryPendingTelegramSignInStore(new ManualTimeProvider(Start), NewPacer());
        var running = Pending(world, Now.AddMinutes(10));
        await running.Connection.ConnectAsync(CancellationToken.None);
        store.TryReserve(Now, null);
        store.AddReserved(running);
        await running.Gate.WaitAsync();

        var shutdown = store.DisposeAsync().AsTask();

        shutdown.IsCompleted.ShouldBeFalse();
        world.DisposeCalls.ShouldNotContainKey(running.Id);
        await running.Connection.LogOutAsync(CancellationToken.None);
        store.Remove(running.Id).ShouldBe(running);
        await running.Connection.DisposeAsync();
        running.Gate.Release();
        await shutdown;
        world.LogOuts.ShouldBe(1);
        world.DisposeCalls[running.Id].ShouldBe(1);
        world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task Shutdown_leaves_a_step_that_runs_past_the_bound_to_end_its_own_sign_in()
    {
        var world = new FakeTelegram();
        var time = new ManualTimeProvider(Start);
        var store = new InMemoryPendingTelegramSignInStore(time, NewPacer());
        var running = Pending(world, Now.AddMinutes(10));
        var idle = Pending(world, Now.AddMinutes(10));
        foreach (var pending in new[] { running, idle })
        {
            await pending.Connection.ConnectAsync(CancellationToken.None);
            store.TryReserve(Now, null);
            store.AddReserved(pending);
        }

        await running.Gate.WaitAsync();

        var shutdown = store.DisposeAsync().AsTask();
        time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.ShutdownStepWaitSeconds));
        await shutdown;

        world.DisposeCalls[idle.Id].ShouldBe(1);
        world.DisposeCalls.ShouldNotContainKey(running.Id);
        store.Remove(running.Id).ShouldBe(running);
    }

    [Test]
    public async Task Removing_a_sign_in_forgets_its_pacing_entry()
    {
        var (store, pacer, pending) = await PacedAsync(Now.AddMinutes(10));

        store.Remove(pending.Id).ShouldBe(pending);

        pacer.WaitTurnAsync(pending.Id, CancellationToken.None).IsCompleted.ShouldBeTrue();
    }

    [Test]
    public async Task The_sweep_forgets_the_pacing_entry_of_every_sign_in_it_ends()
    {
        var (store, pacer, pending) = await PacedAsync(Now.AddMinutes(-1));

        await store.SweepExpiredAsync(Now);

        pacer.WaitTurnAsync(pending.Id, CancellationToken.None).IsCompleted.ShouldBeTrue();
    }

    [Test]
    public async Task A_sweeping_lookup_forgets_the_pacing_entry_of_every_sign_in_it_ends()
    {
        var (store, pacer, pending) = await PacedAsync(Now.AddMinutes(-1));

        store.Find(pending.Id, Now, out var expired).ShouldBeNull();

        expired.ShouldBeTrue();
        pacer.WaitTurnAsync(pending.Id, CancellationToken.None).IsCompleted.ShouldBeTrue();
    }

    [Test]
    public async Task A_sweeping_reservation_forgets_the_pacing_entry_of_every_sign_in_it_ends()
    {
        var (store, pacer, pending) = await PacedAsync(Now.AddMinutes(-1));

        store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);

        pacer.WaitTurnAsync(pending.Id, CancellationToken.None).IsCompleted.ShouldBeTrue();
    }

    [Test]
    public async Task Shutdown_forgets_the_pacing_entry_of_every_sign_in_it_ends()
    {
        var (store, pacer, pending) = await PacedAsync(Now.AddMinutes(10));

        await store.DisposeAsync();

        pacer.WaitTurnAsync(pending.Id, CancellationToken.None).IsCompleted.ShouldBeTrue();
    }

    [Test]
    public async Task A_sign_in_that_still_waits_keeps_its_pacing_entry_through_lookups_reservations_and_sweeps()
    {
        var (store, pacer, pending) = await PacedAsync(Now.AddMinutes(10));

        store.Find(pending.Id).ShouldBe(pending);
        store.Find(pending.Id, Now, out var expired).ShouldBe(pending);
        expired.ShouldBeFalse();
        store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        await store.SweepExpiredAsync(Now);
        store.Remove(Guid.NewGuid()).ShouldBeNull();

        pacer.WaitTurnAsync(pending.Id, CancellationToken.None).IsCompleted.ShouldBeFalse();
    }

    private static async Task<(InMemoryPendingTelegramSignInStore Store, TelegramCallPacer Pacer, PendingTelegramSignIn Pending)> PacedAsync(
        DateTime expiresUtc)
    {
        var pacer = new TelegramCallPacer(new ManualTimeProvider(Start), TimeSpan.FromMilliseconds(TelegramDefaults.MinCallSpacingMilliseconds));
        var store = new InMemoryPendingTelegramSignInStore(TimeProvider.System, pacer);
        var pending = Pending(new FakeTelegram(), expiresUtc);
        store.TryReserve(Now.AddMinutes(-20), null).ShouldBe(TelegramSignInReservation.Reserved);
        store.AddReserved(pending);
        await pacer.WaitTurnAsync(pending.Id, CancellationToken.None);
        return (store, pacer, pending);
    }

    private static TelegramCallPacer NewPacer() =>
        new(TimeProvider.System, TimeSpan.FromMilliseconds(TelegramDefaults.MinCallSpacingMilliseconds));

    private static PendingTelegramSignIn Pending(FakeTelegram world, DateTime expiresUtc, Guid? accountId = null)
    {
        var id = Guid.NewGuid();
        return new PendingTelegramSignIn
        {
            Id = id,
            Connection = new FakeTelegramConnectionFactory(world).Create(
                new TelegramConnectionRequest(id, 1, "h", null, TelegramConnectionPurpose.SignIn, NotificationReadMode.None, 0)),
            ExpiresUtc = expiresUtc,
            AccountId = accountId,
        };
    }
}
