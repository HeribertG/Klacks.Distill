// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Greeting;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The memory of the installation day: the full greeting is given once and atomically, the model calls are limited, a new day starts
/// over.
/// </summary>
[TestFixture]
public class StartGreetingDayLedgerTests
{
    private const int Contenders = 64;

    private static readonly DateOnly Day = new(2026, 12, 3);

    [Test]
    public void The_full_greeting_is_given_once_per_day()
    {
        var ledger = new StartGreetingDayLedger();

        ledger.TryClaimFull(Day).ShouldBeTrue();
        ledger.TryClaimFull(Day).ShouldBeFalse();
        ledger.TryClaimFull(Day).ShouldBeFalse();
    }

    [Test]
    public async Task Of_many_simultaneous_requests_exactly_one_gets_the_full_greeting()
    {
        var ledger = new StartGreetingDayLedger();
        using var start = new ManualResetEventSlim(false);

        var claims = Enumerable.Range(0, Contenders)
            .Select(_ => Task.Run(() =>
            {
                start.Wait();
                return ledger.TryClaimFull(Day);
            }))
            .ToList();
        start.Set();

        (await Task.WhenAll(claims)).Count(claimed => claimed).ShouldBe(1);
    }

    [Test]
    public void A_new_day_gives_the_full_greeting_again()
    {
        var ledger = new StartGreetingDayLedger();
        ledger.TryClaimFull(Day).ShouldBeTrue();

        ledger.TryClaimFull(Day.AddDays(1)).ShouldBeTrue();
        ledger.TryClaimFull(Day.AddDays(1)).ShouldBeFalse();
    }

    [Test]
    public void The_model_calls_of_a_day_are_limited_and_a_new_day_starts_over()
    {
        var ledger = new StartGreetingDayLedger();

        for (var call = 0; call < StartGreetingDefaults.MaxModelCallsPerDay; call++)
        {
            ledger.TryReserveModelCall(Day).ShouldBeTrue();
        }

        ledger.TryReserveModelCall(Day).ShouldBeFalse();
        ledger.TryReserveModelCall(Day.AddDays(1)).ShouldBeTrue();
    }
}
