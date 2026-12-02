// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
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

        attempts.Take(3).ShouldAllBe(attempt => store.TryAdd(attempt, Now));
        store.HasRoom(Now).ShouldBeFalse();
        store.TryAdd(attempts[3], Now).ShouldBeFalse();
        attempts[3].IsDisposed.ShouldBeFalse();
    }

    [Test]
    public void An_expired_attempt_is_swept_and_its_key_disposed()
    {
        var store = new DiscourseAuthorisationStore();
        var expiring = Pending(Now.AddMinutes(1));
        var lasting = Pending(Now.AddMinutes(10));
        store.TryAdd(expiring, Now);
        store.TryAdd(lasting, Now);

        store.Get(lasting.Id, Now.AddMinutes(2)).ShouldBe(lasting);

        store.Get(expiring.Id, Now.AddMinutes(2)).ShouldBeNull();
        expiring.IsDisposed.ShouldBeTrue();
        lasting.IsDisposed.ShouldBeFalse();
        store.HasRoom(Now.AddMinutes(2)).ShouldBeTrue();
    }

    [Test]
    public void Get_keeps_and_remove_disposes_the_key()
    {
        var store = new DiscourseAuthorisationStore();
        var attempt = Pending(Now.AddMinutes(10));
        store.TryAdd(attempt, Now);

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

    private static PendingDiscourseAuthorisation Pending(DateTime expiresUtc) =>
        new(
            Guid.NewGuid(), Host, "Forum Title", ClientId, Nonce, RSA.Create(2048), DeviceCode, expiresUtc, Now, 5,
            new DiscourseAuthorisationOptions(null, SourceProcessingMode.Distill, true, null), null);
}
