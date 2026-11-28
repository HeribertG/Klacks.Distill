// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The process-wide flood wait of the Telegram sign-ins (plan 1g1, Amendment O, M-6): closed until the end of the wait Telegram named,
/// open again at its end, never shortened by a later shorter wait, and closed for the library's retry threshold when Telegram named no
/// wait. Times are given explicitly, so no test waits.
/// </summary>
[TestFixture]
public class TelegramSignInFloodGateTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void The_gate_stays_closed_until_the_end_of_the_wait()
    {
        var gate = new TelegramSignInFloodGate();

        gate.ClosedUntil(Now).ShouldBeNull();
        gate.Close(Now, 30);

        gate.ClosedUntil(Now).ShouldBe(Now.AddSeconds(30));
        gate.ClosedUntil(Now.AddSeconds(30).AddTicks(-1)).ShouldBe(Now.AddSeconds(30));
        gate.ClosedUntil(Now.AddSeconds(30)).ShouldBeNull();
    }

    [Test]
    public void A_shorter_later_wait_never_shortens_a_longer_one_and_a_longer_one_extends_it()
    {
        var gate = new TelegramSignInFloodGate();

        gate.Close(Now, 60);
        gate.Close(Now, 10);
        gate.ClosedUntil(Now).ShouldBe(Now.AddSeconds(60));

        gate.Close(Now, 90);
        gate.ClosedUntil(Now).ShouldBe(Now.AddSeconds(90));
    }

    [Test]
    public void A_wait_without_seconds_closes_the_gate_for_the_default_flood_wait()
    {
        var gate = new TelegramSignInFloodGate();

        gate.Close(Now, null);

        gate.ClosedUntil(Now).ShouldBe(Now.AddSeconds(TelegramDefaults.DefaultFloodWaitSeconds));
    }
}
