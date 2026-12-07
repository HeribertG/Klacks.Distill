// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Tests.Api;
using Microsoft.AspNetCore.DataProtection;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The library-free passkey rules: the signature counter must grow except 0 after 0, a label is trimmed and refused when empty, too
/// long or with a control character; the passkey way has its own address counter; the ceremony store hands a ceremony out once, never
/// after its end, and drops the oldest beyond its limit.
/// </summary>
[TestFixture]
public class PasskeyRulesTests
{
    private const int AnonymousFlood = 3000;

    private static readonly IDataProtectionProvider SharedProtection = new EphemeralDataProtectionProvider();

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    [TestCase(0, 0, true)]
    [TestCase(0, 1, true)]
    [TestCase(5, 6, true)]
    [TestCase(5, 5, false)]
    [TestCase(5, 3, false)]
    [TestCase(5, 0, false)]
    public void The_signature_counter_must_grow_except_zero_after_zero(long stored, long presented, bool acceptable) =>
        PasskeyRules.IsSignCountAcceptable(stored, presented).ShouldBe(acceptable);

    [Test]
    public void A_label_is_trimmed_and_refused_when_empty_too_long_or_with_a_control_character()
    {
        PasskeyRules.NormalizeLabel("  iPhone  ").ShouldBe("iPhone");
        PasskeyRules.NormalizeLabel(null).ShouldBeNull();
        PasskeyRules.NormalizeLabel("   ").ShouldBeNull();
        PasskeyRules.NormalizeLabel(new string('a', PasskeyDefaults.LabelMaxLength)).ShouldNotBeNull();
        PasskeyRules.NormalizeLabel(new string('a', PasskeyDefaults.LabelMaxLength + 1)).ShouldBeNull();
        PasskeyRules.NormalizeLabel("a\nb").ShouldBeNull();
    }

    [Test]
    public void The_passkey_way_counts_on_its_own_address_counter_only()
    {
        var counter = AuthThrottleCounters.ForPasskey("2001:db8:1:2:3:4:5:6").Single();

        counter.Key.ShouldBe("pk:ip:2001:db8:1:2::/64");
        counter.Scope.ShouldBe(AuthThrottleScope.PasskeyAddress);
        AuthThrottleCounters.ForPassword("2001:db8:1:2:3:4:5:6", DeploymentMode.Internet).ShouldNotContain(other => other.Key == counter.Key);
    }

    [Test]
    public void A_ceremony_is_handed_out_once_and_never_after_its_end()
    {
        var store = NewStore();
        var ends = Start.UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var first = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, "{\"challenge\":\"a\"}", ends));
        var second = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, "{\"challenge\":\"b\"}", ends));

        store.TakeFor(first, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldNotBeNull();
        store.TakeFor(first, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(second, PasskeyCeremonyPurpose.SignIn, null, ends).ShouldBeNull();
        store.TakeFor(null, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor("unknown", PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldBeNull();
    }

    [Test]
    public void A_refused_sign_in_gives_its_challenge_back_and_a_passed_one_is_never_taken_again()
    {
        var store = NewStore();
        var ends = Start.UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var id = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, "{\"challenge\":\"c\"}", ends));

        var refused = store.TakeFor(id, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldNotBeNull();
        store.Release(refused);

        store.TakeFor(id, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldNotBeNull();
        store.TakeFor(id, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldBeNull();
    }

    [Test]
    public void A_sign_in_ceremony_is_sealed_and_handed_out_only_for_the_sign_in()
    {
        var store = NewStore();
        var ends = Start.UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var id = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, "{\"challenge\":\"d\"}", ends));

        id.ShouldNotContain("challenge");
        new PasskeyCeremonyStore(new AdjustableTimeProvider(Start), new EphemeralDataProtectionProvider())
            .TakeFor(id, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(id[..^2] + (id[^2] == 'A' ? "BA" : "AA"), PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(id, PasskeyCeremonyPurpose.StepUp, Guid.NewGuid(), Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(id, PasskeyCeremonyPurpose.StepUp, null, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(id, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldNotBeNull();
    }

    [Test]
    public void A_ceremony_is_handed_out_only_for_its_purpose_and_session_and_is_used_up_by_a_wrong_take()
    {
        var store = NewStore();
        var session = Guid.NewGuid();
        var ends = Start.UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var stepUp = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.StepUp, session, "{}", ends));
        var registration = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.Registration, session, "{}", ends));

        store.TakeFor(stepUp, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(stepUp, PasskeyCeremonyPurpose.StepUp, session, Start.UtcDateTime).ShouldNotBeNull();
        store.TakeFor(registration, PasskeyCeremonyPurpose.Registration, Guid.NewGuid(), Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(registration, PasskeyCeremonyPurpose.Registration, session, Start.UtcDateTime).ShouldBeNull();
    }

    [Test]
    public void An_anonymous_flood_never_evicts_the_owners_sign_in_and_sessions_drop_only_their_own_oldest()
    {
        var store = NewStore();
        var session = Guid.NewGuid();
        var ends = Start.UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var owner = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, "{\"challenge\":\"owner\"}", ends));
        var stepUp = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.StepUp, session, "{}", ends.AddSeconds(-1)));
        var flood = Enumerable.Range(0, AnonymousFlood)
            .Select(index => store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, $"{{\"challenge\":\"{index}\"}}", ends)))
            .ToList();
        foreach (var id in flood)
        {
            store.Release(store.TakeFor(id, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldNotBeNull());
        }

        store.TakeFor(owner, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldNotBeNull();
        store.TakeFor(stepUp, PasskeyCeremonyPurpose.StepUp, session, Start.UtcDateTime).ShouldNotBeNull();

        var sessionIds = Enumerable.Range(0, PasskeyDefaults.MaxPendingSessionCeremonies + 1)
            .Select(index => store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.Registration, session, "{}", ends.AddSeconds(index))))
            .ToList();
        store.TakeFor(sessionIds[0], PasskeyCeremonyPurpose.Registration, session, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(sessionIds[1], PasskeyCeremonyPurpose.Registration, session, Start.UtcDateTime).ShouldNotBeNull();
    }

    [Test]
    public void The_setup_ceremony_has_one_slot_answered_once_by_the_id_of_the_latest_start_only()
    {
        var store = NewStore();
        var ends = Start.UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var replaced = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SetupRegistration, null, "{\"challenge\":\"s1\"}", ends));
        var latest = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SetupRegistration, null, "{\"challenge\":\"s2\"}", ends));

        store.TakeFor(replaced, PasskeyCeremonyPurpose.SetupRegistration, null, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(latest, PasskeyCeremonyPurpose.SignIn, null, Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(latest, PasskeyCeremonyPurpose.Registration, Guid.NewGuid(), Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(latest, PasskeyCeremonyPurpose.SetupRegistration, Guid.NewGuid(), Start.UtcDateTime).ShouldBeNull();
        store.TakeFor(latest, PasskeyCeremonyPurpose.SetupRegistration, null, Start.UtcDateTime).ShouldNotBeNull().OptionsJson.ShouldContain("s2");
        store.TakeFor(latest, PasskeyCeremonyPurpose.SetupRegistration, null, Start.UtcDateTime).ShouldBeNull();

        var expired = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SetupRegistration, null, "{}", ends));
        store.TakeFor(expired, PasskeyCeremonyPurpose.SetupRegistration, null, ends).ShouldBeNull();
        store.TakeFor(expired, PasskeyCeremonyPurpose.SetupRegistration, null, Start.UtcDateTime).ShouldBeNull();
    }

    private static PasskeyCeremonyStore NewStore() => new(new AdjustableTimeProvider(Start), SharedProtection);
}
