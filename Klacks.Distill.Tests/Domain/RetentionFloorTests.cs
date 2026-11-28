// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The retention floor: the instant before which (inclusive) a chat message is too old to be taken, and the clamp of a reading
/// window to it.
/// </summary>
[TestFixture]
public class RetentionFloorTests
{
    private const int Days = 90;

    private static readonly DateTime Now = new(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void The_floor_is_the_retention_before_now()
    {
        RetentionFloor.Of(Now, Days).ShouldBe(Now.AddDays(-Days));
    }

    [TestCase(-1, true)]
    [TestCase(0, true)]
    [TestCase(1, false)]
    public void A_message_at_or_before_the_floor_is_too_old(int secondsAfterTheFloor, bool tooOld)
    {
        var floor = RetentionFloor.Of(Now, Days);

        RetentionFloor.IsTooOld(floor.AddSeconds(secondsAfterTheFloor), floor).ShouldBe(tooOld);
    }

    [Test]
    public void A_window_start_is_lifted_to_the_floor_and_a_later_one_is_kept()
    {
        var floor = RetentionFloor.Of(Now, Days);

        RetentionFloor.NoEarlierThan(floor.AddDays(-1), floor).ShouldBe(floor);
        RetentionFloor.NoEarlierThan(floor.AddDays(1), floor).ShouldBe(floor.AddDays(1));
    }
}
