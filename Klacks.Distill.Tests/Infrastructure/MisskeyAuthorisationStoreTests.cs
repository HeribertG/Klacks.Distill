// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The in-memory store of pending Misskey authorisations: at most three (reserved slots included), expired ones swept, and the string
/// form of an attempt shows no host, session, server name, token or identity.
/// </summary>
[TestFixture]
public class MisskeyAuthorisationStoreTests
{
    private const string Host = "misskey.example";
    private const string Session = "6f1c2d3e-4a5b-4c6d-8e7f-0a1b2c3d4e5f";

    private static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_fourth_pending_attempt_is_refused()
    {
        var store = new MisskeyAuthorisationStore();
        var attempts = Enumerable.Range(0, 4).Select(_ => Pending(Now.AddMinutes(10))).ToList();

        attempts.Take(3).ShouldAllBe(attempt => Add(store, attempt));
        store.TryReserve(Now).ShouldBeFalse();
        Add(store, attempts[3]).ShouldBeFalse();
        store.Get(attempts[3].Id, Now).ShouldBeNull();
    }

    [Test]
    public void A_reserved_slot_counts_until_it_is_committed_or_released()
    {
        var store = new MisskeyAuthorisationStore();

        Enumerable.Range(0, 3).ShouldAllBe(_ => store.TryReserve(Now));
        store.TryReserve(Now).ShouldBeFalse();

        store.Release();
        store.TryReserve(Now).ShouldBeTrue();
        store.TryReserve(Now).ShouldBeFalse();

        var committed = Pending(Now.AddMinutes(10));
        store.Commit(committed);
        store.Get(committed.Id, Now).ShouldBe(committed);
        store.TryReserve(Now).ShouldBeFalse();
    }

    [Test]
    public async Task Concurrent_reservations_never_exceed_the_limit()
    {
        var store = new MisskeyAuthorisationStore();

        var results = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(() => store.TryReserve(Now))));

        results.Count(reserved => reserved).ShouldBe(3);
    }

    [Test]
    public void An_expired_attempt_is_swept()
    {
        var store = new MisskeyAuthorisationStore();
        var expiring = Pending(Now.AddMinutes(1));
        var lasting = Pending(Now.AddMinutes(10));
        Add(store, expiring);
        Add(store, lasting);

        store.Get(expiring.Id, Now.AddMinutes(1)).ShouldBe(expiring);
        store.Get(lasting.Id, Now.AddMinutes(2)).ShouldBe(lasting);

        store.Get(expiring.Id, Now.AddMinutes(2)).ShouldBeNull();
        store.TryReserve(Now.AddMinutes(2)).ShouldBeTrue();
        store.TryReserve(Now.AddMinutes(2)).ShouldBeTrue();
        store.TryReserve(Now.AddMinutes(2)).ShouldBeFalse();
    }

    [Test]
    public void An_attempt_past_its_deadline_stays_findable_for_the_grace_and_is_then_swept()
    {
        var store = new MisskeyAuthorisationStore();
        var attempt = Pending(Now.AddMinutes(1));
        Add(store, attempt);
        var deadline = Now.AddMinutes(1);

        store.Get(attempt.Id, deadline.AddSeconds(1)).ShouldBe(attempt);
        store.Get(attempt.Id, deadline.AddSeconds(MisskeyDefaults.ExpiredGraceSeconds)).ShouldBe(attempt);

        store.Get(attempt.Id, deadline.AddSeconds(MisskeyDefaults.ExpiredGraceSeconds + 1)).ShouldBeNull();
    }

    [Test]
    public void An_attempt_past_its_deadline_no_longer_takes_a_slot_but_is_still_found()
    {
        var store = new MisskeyAuthorisationStore();
        var dead = Pending(Now.AddMinutes(1));
        Add(store, dead);
        Add(store, Pending(Now.AddMinutes(10)));
        Add(store, Pending(Now.AddMinutes(10)));
        store.TryReserve(Now).ShouldBeFalse();
        var afterDeadline = Now.AddMinutes(1).AddSeconds(1);

        store.TryReserve(afterDeadline).ShouldBeTrue();
        store.TryReserve(afterDeadline).ShouldBeFalse();
        store.Get(dead.Id, afterDeadline).ShouldBe(dead);
    }

    [Test]
    public void Remove_is_true_once_and_ignores_unknown_ids()
    {
        var store = new MisskeyAuthorisationStore();
        var attempt = Pending(Now.AddMinutes(10));
        Add(store, attempt);

        store.Remove(attempt.Id).ShouldBeTrue();
        store.Remove(attempt.Id).ShouldBeFalse();
        store.Remove(Guid.NewGuid()).ShouldBeFalse();
        store.Get(attempt.Id, Now).ShouldBeNull();
    }

    [Test]
    public void The_string_form_shows_no_host_session_or_token()
    {
        var renewId = Guid.NewGuid();
        var attempt = new PendingMisskeyAuthorisation(
            Guid.NewGuid(), Host, Session, Now.AddMinutes(10), Now,
            new MisskeyAuthorisationOptions("Display Marker", SourceProcessingMode.Distill, true, "icon-marker"), renewId)
        {
            ProtectedToken = "protected-token-marker",
            Identity = new MisskeyIdentity("9z0aaaaaaa", "owner-marker"),
        };

        var text = attempt.ToString();

        text.ShouldContain(attempt.Id.ToString());
        text.ShouldContain(renewId.ToString());
        text.ShouldNotContain(Host);
        text.ShouldNotContain(Session);
        text.ShouldNotContain("protected-token-marker");
        text.ShouldNotContain("9z0aaaaaaa");
        text.ShouldNotContain("owner-marker");
        text.ShouldNotContain("Display Marker");
    }

    private static bool Add(MisskeyAuthorisationStore store, PendingMisskeyAuthorisation attempt)
    {
        if (!store.TryReserve(Now))
        {
            return false;
        }

        store.Commit(attempt);
        return true;
    }

    private static PendingMisskeyAuthorisation Pending(DateTime expiresUtc) =>
        new(
            Guid.NewGuid(), Host, Session, expiresUtc, Now,
            new MisskeyAuthorisationOptions(null, SourceProcessingMode.Distill, true, null), null);
}
