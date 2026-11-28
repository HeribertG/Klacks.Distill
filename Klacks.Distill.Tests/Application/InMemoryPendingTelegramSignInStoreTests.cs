// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class InMemoryPendingTelegramSignInStoreTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void At_most_two_sign_ins_wait_and_a_reservation_counts()
    {
        var store = new InMemoryPendingTelegramSignInStore();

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
        var store = new InMemoryPendingTelegramSignInStore();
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
        var store = new InMemoryPendingTelegramSignInStore();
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
        var store = new InMemoryPendingTelegramSignInStore();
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
    public void Remove_returns_the_sign_in_once()
    {
        var store = new InMemoryPendingTelegramSignInStore();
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
        var store = new InMemoryPendingTelegramSignInStore();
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
        var store = new InMemoryPendingTelegramSignInStore();
        var pending = Pending(world, Now.AddMinutes(10));
        await pending.Connection.ConnectAsync(CancellationToken.None);
        store.TryReserve(Now, null);
        store.AddReserved(pending);

        store.Dispose();

        world.OpenConnections.ShouldBe(0);
    }

    private static PendingTelegramSignIn Pending(FakeTelegram world, DateTime expiresUtc, Guid? accountId = null)
    {
        var id = Guid.NewGuid();
        return new PendingTelegramSignIn
        {
            Id = id,
            Connection = new FakeTelegramConnectionFactory(world).Create(
                new TelegramConnectionRequest(id, 1, "h", null, TelegramConnectionPurpose.SignIn, false, 0)),
            ExpiresUtc = expiresUtc,
            AccountId = accountId,
        };
    }
}
