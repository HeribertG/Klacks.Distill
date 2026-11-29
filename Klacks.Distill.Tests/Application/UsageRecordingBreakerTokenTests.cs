// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The tally of unstored usage never lowers a day for a negative count and never overflows.
/// </summary>
[TestFixture]
public class UsageRecordingBreakerTokenTests
{
    private static readonly DateOnly Day = new(2026, 11, 29);

    [Test]
    public void A_negative_count_does_not_lower_the_tally_and_a_huge_one_is_capped()
    {
        var breaker = new UsageRecordingBreaker();

        breaker.RecordFailedWrite(Day, 100, 0);
        breaker.RecordFailedWrite(Day, -100, -5);
        var afterNegative = breaker.UnwrittenTokens(Day);
        breaker.RecordFailedWrite(Day, int.MaxValue, int.MaxValue);
        breaker.RecordFailedWrite(Day, int.MaxValue, int.MaxValue);

        afterNegative.ShouldBe(100);
        breaker.UnwrittenTokens(Day).ShouldBe(int.MaxValue);
    }
}
