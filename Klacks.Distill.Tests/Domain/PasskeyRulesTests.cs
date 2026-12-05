// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Tests.Api;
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
        var time = new AdjustableTimeProvider(Start);
        var store = new InMemoryPasskeyCeremonyStore(time);
        var ends = Start.UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var first = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, "{}", ends));
        var second = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, "{}", ends));

        store.Take(first, Start.UtcDateTime).ShouldNotBeNull();
        store.Take(first, Start.UtcDateTime).ShouldBeNull();
        store.Take(second, ends).ShouldBeNull();
        store.Take(null, Start.UtcDateTime).ShouldBeNull();
        store.Take("unknown", Start.UtcDateTime).ShouldBeNull();
    }

    [Test]
    public void Beyond_its_budget_the_store_drops_the_oldest_ceremony_of_the_same_kind_only()
    {
        var store = new InMemoryPasskeyCeremonyStore(new AdjustableTimeProvider(Start));
        var session = Guid.NewGuid();
        var ends = Start.UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var stepUp = store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.StepUp, session, "{}", ends.AddSeconds(-1)));
        var ids = Enumerable.Range(0, PasskeyDefaults.MaxPendingSignInCeremonies + 1)
            .Select(index => store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.SignIn, null, "{}", ends.AddSeconds(index))))
            .ToList();

        store.Take(ids[0], Start.UtcDateTime).ShouldBeNull();
        store.Take(ids[^1], Start.UtcDateTime).ShouldNotBeNull();
        store.Take(ids[1], Start.UtcDateTime).ShouldNotBeNull();
        store.Take(stepUp, Start.UtcDateTime).ShouldNotBeNull();

        var sessionIds = Enumerable.Range(0, PasskeyDefaults.MaxPendingSessionCeremonies + 1)
            .Select(index => store.Begin(new PendingPasskeyCeremony(PasskeyCeremonyPurpose.Registration, session, "{}", ends.AddSeconds(index))))
            .ToList();
        store.Take(sessionIds[0], Start.UtcDateTime).ShouldBeNull();
        store.Take(sessionIds[1], Start.UtcDateTime).ShouldNotBeNull();
        store.Take(ids[2], Start.UtcDateTime).ShouldNotBeNull();
    }
}
