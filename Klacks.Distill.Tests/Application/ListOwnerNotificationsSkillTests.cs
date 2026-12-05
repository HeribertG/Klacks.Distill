// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The list_owner_notifications skill reports the open notifications by kind and count, the channel state, the quiet hours and the next
/// allowed time through the overview query only, and its result carries no id, key, name, token or chat id.
/// </summary>
[TestFixture]
public class ListOwnerNotificationsSkillTests
{
    private static readonly DateTime FirstDue = new(2026, 12, 3, 5, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime NextAllowed = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

    private IRequestHandler<ListOpenOwnerNotificationsQuery, OwnerNotificationOverview> _overview = null!;

    [SetUp]
    public void SetUp()
    {
        _overview = Substitute.For<IRequestHandler<ListOpenOwnerNotificationsQuery, OwnerNotificationOverview>>();
    }

    [Test]
    public async Task The_result_has_kinds_counts_and_states_only()
    {
        _overview.Handle(Arg.Any<ListOpenOwnerNotificationsQuery>(), Arg.Any<CancellationToken>()).Returns(new OwnerNotificationOverview(
            [new OwnerNotificationGroup(OwnerNotificationKind.DeadlineSoon, 2, FirstDue, false)],
            OwnerNotificationChannelState.Ready, true, true, false, NextAllowed));

        var result = await new ListOwnerNotificationsSkill(_overview).ExecuteAsync(Call(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeFalse();
        var data = result.Data.ShouldBeOfType<AssistantOwnerNotificationsResult>();
        data.Groups.ShouldBe([new AssistantOwnerNotificationGroup(OwnerNotificationKind.DeadlineSoon, 2, FirstDue, false)]);
        data.TelegramConfigured.ShouldBeTrue();
        data.ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);
        data.QuietNow.ShouldBeFalse();
        data.NextAllowedUtc.ShouldBe(NextAllowed);
        data.FetchFailureHours.ShouldBe(3);
        data.QuietHours.ShouldBe("22:00-07:00");
        var names = MemberNames(result);
        names.ShouldBe(
            [
                "Groups", "Kind", "Count", "FirstDueUtc", "Reported", "TelegramConfigured", "ChannelState", "QuietNow", "NextAllowedUtc",
                "FetchFailureHours", "QuietHours",
            ],
            ignoreOrder: true);
        names.ShouldNotContain(name => ForbiddenMemberNames.Contains(name) || name.Contains("Key") || name.Contains("Subject")
            || name.Contains("Name") || name.Contains("ChatId") || name.EndsWith("Id", StringComparison.Ordinal));
    }

    [Test]
    public async Task An_empty_overview_gives_an_empty_group_list_and_a_free_schedule()
    {
        _overview.Handle(Arg.Any<ListOpenOwnerNotificationsQuery>(), Arg.Any<CancellationToken>()).Returns(new OwnerNotificationOverview(
            [], OwnerNotificationChannelState.NotConfigured, false, false, true, null));

        var result = await new ListOwnerNotificationsSkill(_overview).ExecuteAsync(Call(), CancellationToken.None);

        var data = result.Data.ShouldBeOfType<AssistantOwnerNotificationsResult>();
        data.Groups.ShouldBeEmpty();
        data.TelegramConfigured.ShouldBeFalse();
        data.QuietNow.ShouldBeTrue();
        data.NextAllowedUtc.ShouldBeNull();
    }

    [Test]
    public void It_is_read_only_and_takes_no_parameter()
    {
        var skill = new ListOwnerNotificationsSkill(_overview);

        skill.IsReadOnly.ShouldBeTrue();
        skill.Name.ShouldBe("list_owner_notifications");
        skill.Parameters.ShouldBeEmpty();
        skill.Description.ShouldContain("cannot send");
    }
}
