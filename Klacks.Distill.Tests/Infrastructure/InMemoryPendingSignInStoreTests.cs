// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class InMemoryPendingSignInStoreTests
{
    private const string DeviceCode = "device-code-marker-9a1b";
    private const int IntervalSeconds = 5;
    private const int LifetimeSeconds = 900;
    private const int Capacity = 3;
    private const int SlowDownStepSeconds = 5;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private InMemoryPendingSignInStore _store = null!;

    [SetUp]
    public void SetUp() => _store = new InMemoryPendingSignInStore();

    [Test]
    public void An_added_sign_in_is_found_until_it_is_removed()
    {
        var signIn = NewSignIn(Now);

        _store.TryAdd(signIn, Now).ShouldBeTrue();
        _store.Find(signIn.Id).ShouldBeSameAs(signIn);
        _store.Remove(signIn.Id);

        _store.Find(signIn.Id).ShouldBeNull();
    }

    [Test]
    public void The_store_holds_at_most_three_sign_ins_until_one_expires()
    {
        for (var index = 0; index < Capacity; index++)
        {
            _store.TryAdd(NewSignIn(Now), Now).ShouldBeTrue();
        }

        _store.TryAdd(NewSignIn(Now), Now).ShouldBeFalse();
        _store.TryAdd(NewSignIn(Now), Now.AddSeconds(LifetimeSeconds)).ShouldBeTrue();
    }

    [Test]
    public void Expired_sign_ins_are_dropped_when_a_new_one_is_added_so_the_store_never_exceeds_its_bound()
    {
        var expired = Enumerable.Range(0, Capacity).Select(_ => NewSignIn(Now)).ToList();
        expired.ForEach(signIn => _store.TryAdd(signIn, Now));
        var later = Now.AddSeconds(LifetimeSeconds);

        for (var index = 0; index < Capacity * 2; index++)
        {
            _store.TryAdd(NewSignIn(later), later);
        }

        expired.ForEach(signIn => _store.Find(signIn.Id).ShouldBeNull());
        _store.TryAdd(NewSignIn(later), later).ShouldBeFalse();
    }

    [Test]
    public void A_reserved_place_counts_against_the_bound_until_it_is_filled_or_released()
    {
        _store.TryReserve(Now).ShouldBeTrue();
        _store.TryReserve(Now).ShouldBeTrue();
        _store.TryAdd(NewSignIn(Now), Now).ShouldBeTrue();

        _store.TryReserve(Now).ShouldBeFalse();
        _store.TryAdd(NewSignIn(Now), Now).ShouldBeFalse();

        var filled = NewSignIn(Now);
        _store.AddReserved(filled);
        _store.Find(filled.Id).ShouldNotBeNull();
        _store.ReleaseReservation();
        _store.TryReserve(Now).ShouldBeTrue();
        _store.TryReserve(Now).ShouldBeFalse();
    }

    [Test]
    public void A_removed_sign_in_frees_its_place()
    {
        var signIns = Enumerable.Range(0, Capacity).Select(_ => NewSignIn(Now)).ToList();
        signIns.ForEach(signIn => _store.TryAdd(signIn, Now));

        _store.Remove(signIns[0].Id);

        _store.TryAdd(NewSignIn(Now), Now).ShouldBeTrue();
    }

    [Test]
    public void A_poll_is_reserved_at_most_once_per_interval()
    {
        var signIn = NewSignIn(Now);
        _store.TryAdd(signIn, Now);

        _store.TryReservePoll(signIn.Id, Now).ShouldBeFalse();
        _store.TryReservePoll(signIn.Id, Now.AddSeconds(IntervalSeconds)).ShouldBeTrue();
        _store.TryReservePoll(signIn.Id, Now.AddSeconds(IntervalSeconds)).ShouldBeFalse();
        _store.TryReservePoll(signIn.Id, Now.AddSeconds(IntervalSeconds * 2)).ShouldBeTrue();
    }

    [Test]
    public void Concurrent_callers_never_both_reserve_the_same_poll()
    {
        var signIn = NewSignIn(Now);
        _store.TryAdd(signIn, Now);
        var due = Now.AddSeconds(IntervalSeconds);

        var reserved = Enumerable.Range(0, 64).AsParallel().Select(_ => _store.TryReservePoll(signIn.Id, due)).ToList();

        reserved.Count(granted => granted).ShouldBe(1);
    }

    [Test]
    public void Slow_down_lengthens_the_interval_and_moves_the_next_poll()
    {
        var signIn = NewSignIn(Now);
        _store.TryAdd(signIn, Now);

        _store.SlowDown(signIn.Id);

        signIn.IntervalSeconds.ShouldBe(IntervalSeconds + SlowDownStepSeconds);
        signIn.NextPollUtc.ShouldBe(Now.AddSeconds(IntervalSeconds + SlowDownStepSeconds));
    }

    [Test]
    public void An_unknown_sign_in_cannot_be_polled_and_slowing_or_removing_it_does_nothing()
    {
        var unknown = Guid.NewGuid();

        _store.TryReservePoll(unknown, Now).ShouldBeFalse();
        Should.NotThrow(() => _store.SlowDown(unknown));
        Should.NotThrow(() => _store.Remove(unknown));
    }

    [Test]
    public void The_text_form_of_a_pending_sign_in_never_shows_the_device_code()
    {
        NewSignIn(Now).ToString().ShouldNotContain(DeviceCode);
    }

    private static PendingMicrosoftSignIn NewSignIn(DateTime now) => new()
    {
        Id = Guid.NewGuid(), DeviceCode = DeviceCode, DisplayName = "Outlook", MailboxAddress = "someone@outlook.com",
        ExpiresUtc = now.AddSeconds(LifetimeSeconds), IntervalSeconds = IntervalSeconds, NextPollUtc = now.AddSeconds(IntervalSeconds),
    };
}
