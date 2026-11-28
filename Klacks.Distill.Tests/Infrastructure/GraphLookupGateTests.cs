// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Graph;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The per-account gate in front of Graph: at most twenty lookups per rolling minute, and closed after a throttle until its wait is
/// over (decision D20).
/// </summary>
[TestFixture]
public class GraphLookupGateTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void The_twenty_first_lookup_within_a_minute_is_refused()
    {
        var gate = new GraphLookupGate();
        var account = Guid.NewGuid();

        for (var lookup = 0; lookup < MailOpenLinkDefaults.MaxLookupsPerMinute; lookup++)
        {
            gate.TryEnter(account, Now).ShouldBeTrue();
        }

        gate.TryEnter(account, Now).ShouldBeFalse();
        gate.TryEnter(Guid.NewGuid(), Now).ShouldBeTrue();
        gate.TryEnter(account, Now.AddSeconds(MailOpenLinkDefaults.LookupWindowSeconds)).ShouldBeTrue();
    }

    [Test]
    public void A_throttle_closes_the_gate_for_its_wait()
    {
        var gate = new GraphLookupGate();
        var account = Guid.NewGuid();

        gate.Close(account, Now, 17);

        gate.ClosedForSeconds(account, Now).ShouldBe(17);
        gate.TryEnter(account, Now).ShouldBeFalse();
        gate.ClosedForSeconds(account, Now.AddSeconds(17)).ShouldBeNull();
    }

    [Test]
    public void A_throttle_without_seconds_closes_the_gate_for_a_minute()
    {
        var gate = new GraphLookupGate();
        var account = Guid.NewGuid();

        gate.Close(account, Now, null);

        gate.ClosedForSeconds(account, Now).ShouldBe(MailOpenLinkDefaults.DefaultThrottleSeconds);
    }

    [Test]
    public void A_later_shorter_wait_never_shortens_an_earlier_one_and_a_wait_is_capped()
    {
        var gate = new GraphLookupGate();
        var account = Guid.NewGuid();

        gate.Close(account, Now, 99999);
        gate.Close(account, Now, 5);

        gate.ClosedForSeconds(account, Now).ShouldBe(MailOpenLinkDefaults.MaxRetryAfterSeconds);
    }
}
