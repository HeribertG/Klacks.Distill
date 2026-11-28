// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A flood wait closes one account until its end (design 3.6, decision D24): the gate is open again at the end, a shorter later wait never
/// shortens a longer one, and other accounts stay open. Times are given explicitly, so no test waits.
/// </summary>
[TestFixture]
public class TelegramFloodGateTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_closed_account_stays_closed_until_the_end_of_the_wait()
    {
        var gate = new TelegramFloodGate();
        var account = Guid.NewGuid();
        var until = Now.AddSeconds(30);

        gate.ClosedUntil(account, Now).ShouldBeNull();
        gate.Close(account, until);

        gate.ClosedUntil(account, Now).ShouldBe(until);
        gate.ClosedUntil(account, until.AddTicks(-1)).ShouldBe(until);
        gate.ClosedUntil(account, until).ShouldBeNull();
    }

    [Test]
    public void A_shorter_later_wait_never_shortens_a_longer_one_and_a_longer_one_extends_it()
    {
        var gate = new TelegramFloodGate();
        var account = Guid.NewGuid();

        gate.Close(account, Now.AddSeconds(60));
        gate.Close(account, Now.AddSeconds(10));
        gate.ClosedUntil(account, Now).ShouldBe(Now.AddSeconds(60));

        gate.Close(account, Now.AddSeconds(90));
        gate.ClosedUntil(account, Now).ShouldBe(Now.AddSeconds(90));
    }

    [Test]
    public void Another_account_stays_open()
    {
        var gate = new TelegramFloodGate();

        gate.Close(Guid.NewGuid(), Now.AddSeconds(60));

        gate.ClosedUntil(Guid.NewGuid(), Now).ShouldBeNull();
    }
}
