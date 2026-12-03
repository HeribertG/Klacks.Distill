// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The in-memory store of pending Discourse authorisations: at most three, expired ones swept and their keys disposed, removal
/// disposes, and the string form of an attempt shows no secret.
/// </summary>
[TestFixture]
public class DiscourseAuthorisationStoreTests
{
    private const string Host = "forum.example";
    private const string Nonce = "00112233445566778899aabbccddeeff";
    private const string DeviceCode = "aa11bb22cc33dd44ee55ff6677889900aa11bb22cc33dd44ee55ff6677889900";
    private const string ClientId = "fedcba9876543210fedcba9876543210";

    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_fourth_pending_attempt_is_refused()
    {
        var store = new DiscourseAuthorisationStore();
        var attempts = Enumerable.Range(0, 4).Select(_ => Pending(Now.AddMinutes(10))).ToList();

        attempts.Take(3).ShouldAllBe(attempt => Add(store, attempt));
        store.TryReserve(Now).ShouldBeFalse();
        Add(store, attempts[3]).ShouldBeFalse();
        attempts[3].IsDisposed.ShouldBeFalse();
    }

    [Test]
    public void A_reserved_slot_counts_until_it_is_committed_or_released()
    {
        var store = new DiscourseAuthorisationStore();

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
        var store = new DiscourseAuthorisationStore();

        var results = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(() => store.TryReserve(Now))));

        results.Count(reserved => reserved).ShouldBe(3);
    }

    [Test]
    public void A_swept_attempt_frees_its_slot_but_a_reservation_survives_the_sweep()
    {
        var store = new DiscourseAuthorisationStore();
        Add(store, Pending(Now.AddMinutes(1)));
        store.TryReserve(Now).ShouldBeTrue();
        store.TryReserve(Now).ShouldBeTrue();
        store.TryReserve(Now).ShouldBeFalse();

        store.TryReserve(Now.AddMinutes(2)).ShouldBeTrue();
        store.TryReserve(Now.AddMinutes(2)).ShouldBeFalse();
    }

    [Test]
    public void An_expired_attempt_is_swept_and_its_key_disposed()
    {
        var store = new DiscourseAuthorisationStore();
        var expiring = Pending(Now.AddMinutes(1));
        var lasting = Pending(Now.AddMinutes(10));
        Add(store, expiring);
        Add(store, lasting);

        store.Get(lasting.Id, Now.AddMinutes(2)).ShouldBe(lasting);

        store.Get(expiring.Id, Now.AddMinutes(2)).ShouldBeNull();
        expiring.IsDisposed.ShouldBeTrue();
        lasting.IsDisposed.ShouldBeFalse();
        store.TryReserve(Now.AddMinutes(2)).ShouldBeTrue();
    }

    [Test]
    public void An_attempt_past_its_deadline_stays_findable_for_the_grace_and_is_then_swept_with_its_key_disposed()
    {
        var store = new DiscourseAuthorisationStore();
        var attempt = Pending(Now.AddMinutes(1));
        Add(store, attempt);
        var deadline = Now.AddMinutes(1);
        var graceSeconds = 5 * DiscourseDefaults.ExpiredGracePollIntervals;

        store.Get(attempt.Id, deadline.AddSeconds(1)).ShouldBe(attempt);
        store.Get(attempt.Id, deadline.AddSeconds(graceSeconds)).ShouldBe(attempt);
        attempt.IsDisposed.ShouldBeFalse();

        store.Get(attempt.Id, deadline.AddSeconds(graceSeconds + 1)).ShouldBeNull();
        attempt.IsDisposed.ShouldBeTrue();
    }

    [Test]
    public void An_attempt_past_its_deadline_no_longer_takes_a_slot_but_is_still_found()
    {
        var store = new DiscourseAuthorisationStore();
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
    public void Get_keeps_and_remove_disposes_the_key()
    {
        var store = new DiscourseAuthorisationStore();
        var attempt = Pending(Now.AddMinutes(10));
        Add(store, attempt);

        store.Get(attempt.Id, Now).ShouldBe(attempt);
        store.Get(attempt.Id, Now).ShouldBe(attempt);
        attempt.IsDisposed.ShouldBeFalse();

        store.Remove(attempt.Id);

        attempt.IsDisposed.ShouldBeTrue();
        store.Get(attempt.Id, Now).ShouldBeNull();
        store.Remove(attempt.Id);
        store.Remove(Guid.NewGuid());
    }

    [Test]
    public void The_private_key_is_disposed_right_after_it_decrypted_the_key()
    {
        using var rsa = RSA.Create(2048);
        var attempt = PendingWith(rsa);
        var payload = Convert.ToBase64String(rsa.Encrypt(
            System.Text.Encoding.UTF8.GetBytes("{\"key\":\"a1b2c3d4e5f60718293a4b5c6d7e8f90\",\"nonce\":\"" + Nonce + "\",\"api\":4}"),
            RSAEncryptionPadding.OaepSHA1));

        attempt.DecryptKey(payload).ShouldBe("a1b2c3d4e5f60718293a4b5c6d7e8f90");

        Should.Throw<ObjectDisposedException>(() => rsa.ExportParameters(true));
        attempt.DecryptKey(payload).ShouldBeNull();
        attempt.IsDisposed.ShouldBeFalse();
        Should.NotThrow(attempt.Dispose);
    }

    [Test]
    public void A_payload_that_fails_to_decrypt_keeps_the_private_key()
    {
        using var rsa = RSA.Create(2048);
        var attempt = PendingWith(rsa);

        attempt.DecryptKey("AAAA").ShouldBeNull();

        Should.NotThrow(() => rsa.ExportParameters(true));
    }

    [Test]
    public void A_disposed_attempt_decrypts_nothing()
    {
        var attempt = Pending(Now.AddMinutes(10));
        attempt.Dispose();

        attempt.DecryptKey("AAAA").ShouldBeNull();
    }

    [Test]
    public void The_string_form_shows_no_host_code_nonce_or_key()
    {
        var attempt = Pending(Now.AddMinutes(10));
        attempt.ProtectedKey = "protected-key-marker";

        var text = attempt.ToString();

        text.ShouldContain(attempt.Id.ToString());
        text.ShouldNotContain(Host);
        text.ShouldNotContain(Nonce);
        text.ShouldNotContain(DeviceCode);
        text.ShouldNotContain(ClientId);
        text.ShouldNotContain("protected-key-marker");
        text.ShouldNotContain("Forum Title");
    }

    private static bool Add(DiscourseAuthorisationStore store, PendingDiscourseAuthorisation attempt)
    {
        if (!store.TryReserve(Now))
        {
            return false;
        }

        store.Commit(attempt);
        return true;
    }

    private static PendingDiscourseAuthorisation Pending(DateTime expiresUtc) => PendingWith(RSA.Create(2048), expiresUtc);

    private static PendingDiscourseAuthorisation PendingWith(RSA rsa, DateTime? expiresUtc = null) =>
        new(
            Guid.NewGuid(), Host, "Forum Title", ClientId, Nonce, rsa, DeviceCode, expiresUtc ?? Now.AddMinutes(10), Now, 5,
            new DiscourseAuthorisationOptions(null, SourceProcessingMode.Distill, true, null), null);
}
