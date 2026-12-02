// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// Which notification kinds wait for the quiet hours and the cap. All four kinds of today follow the schedule; an unknown value
/// follows it too, so a later kind can never slip past the cap by being forgotten here.
/// </summary>
[TestFixture]
public class OwnerNotificationKindRulesTests
{
    private const int UnknownKindValue = 999;

    [TestCaseSource(nameof(AllKinds))]
    public void Every_current_kind_follows_the_schedule(OwnerNotificationKind kind)
    {
        OwnerNotificationKindRules.FollowsSchedule(kind).ShouldBeTrue();
    }

    [Test]
    public void An_unknown_kind_follows_the_schedule()
    {
        OwnerNotificationKindRules.FollowsSchedule((OwnerNotificationKind)UnknownKindValue).ShouldBeTrue();
    }

    [Test]
    public void The_four_kinds_exist_with_their_numbers()
    {
        ((int)OwnerNotificationKind.DeadlineSoon).ShouldBe(0);
        ((int)OwnerNotificationKind.SignInLost).ShouldBe(1);
        ((int)OwnerNotificationKind.BudgetUsedUp).ShouldBe(2);
        ((int)OwnerNotificationKind.FetchFailing).ShouldBe(3);
        Enum.GetValues<OwnerNotificationKind>().Length.ShouldBe(4);
    }

    private static IEnumerable<OwnerNotificationKind> AllKinds() => Enum.GetValues<OwnerNotificationKind>();
}
