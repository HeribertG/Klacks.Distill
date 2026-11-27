// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Slack;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class SlackTimestampTests
{
    [TestCase("1764230400.000010", "1764230400.000009", 1)]
    [TestCase("999.900000", "1000.000000", -1)]
    [TestCase("1764230400.100000", "1764230400.1", 0)]
    [TestCase("not-a-ts", "1.000000", -1)]
    public void Timestamps_compare_as_decimal_numbers(string left, string right, int expectedSign)
    {
        Math.Sign(SlackTimestamp.Compare(left, right)).ShouldBe(expectedSign);
    }

    [Test]
    public void Every_timestamp_is_newer_than_no_cursor_and_newer_picks_the_larger()
    {
        SlackTimestamp.IsNewer("1.000001", null).ShouldBeTrue();
        SlackTimestamp.IsNewer("1.000001", "1.000001").ShouldBeFalse();
        SlackTimestamp.Newer("1.000002", "1.000001").ShouldBe("1.000002");
        SlackTimestamp.Newer(null, "1.000001").ShouldBe("1.000001");
    }

    [Test]
    public void A_timestamp_converts_to_utc_and_back()
    {
        var utc = new DateTime(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

        var ts = SlackTimestamp.FromUtc(utc);

        ts.ShouldBe("1795766400.000000");
        SlackTimestamp.ToUtc(ts).ShouldBe(utc);
        SlackTimestamp.ToUtc("1795766400.123456").Kind.ShouldBe(DateTimeKind.Utc);
    }
}
