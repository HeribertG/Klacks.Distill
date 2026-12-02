// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The shape of the notification values: the string form of a condition and a reservation names the type and the kind or the count
/// only (never a key), and the constant tables are frozen.
/// </summary>
[TestFixture]
public class OwnerNotificationShapesTests
{
    private const string Marker = "marker-key";

    [Test]
    public void A_condition_prints_its_type_and_kind_but_not_its_key()
    {
        var text = new OwnerNotificationCondition(OwnerNotificationKind.SignInLost, $"signin:{Marker}", TimeSpan.Zero).ToString();

        text.ShouldContain(nameof(OwnerNotificationCondition));
        text.ShouldContain(nameof(OwnerNotificationKind.SignInLost));
        text.ShouldNotContain(Marker);
    }

    [Test]
    public void A_reservation_prints_its_type_and_row_count_but_no_key()
    {
        var row = new OwnerNotificationEvent { Id = Guid.NewGuid(), Kind = OwnerNotificationKind.SignInLost, SubjectKey = $"signin:{Marker}" };
        var now = new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

        var text = new OwnerNotificationReservation([row], null, now).ToString();

        text.ShouldContain(nameof(OwnerNotificationReservation));
        text.ShouldContain("1");
        text.ShouldNotContain(Marker);
        text.ShouldNotContain(row.Id.ToString());
    }

    [Test]
    public void The_event_stage_is_named_open_reported_or_resolved()
    {
        var row = new OwnerNotificationEvent { Kind = OwnerNotificationKind.BudgetUsedUp };
        row.ToString().ShouldEndWith("Open");
        row.ReportedUtc = DateTime.UtcNow;
        row.ToString().ShouldEndWith("Reported");
        row.ResolvedUtc = DateTime.UtcNow;
        row.ToString().ShouldEndWith("Resolved");
    }

    [Test]
    public void The_constant_tables_are_frozen()
    {
        OwnerNotificationTemplateTexts.ByLanguage.ShouldBeAssignableTo<FrozenDictionary<string, OwnerNotificationTemplateSet>>();
        OwnerNotificationRules.FetchFailureIgnoredErrors.ShouldBeAssignableTo<FrozenSet<string>>();
        OwnerNotificationRules.SignInLostErrorTypeNames.ShouldBeAssignableTo<FrozenSet<string>>();
    }

    [Test]
    public void The_four_language_keys_are_the_constants()
    {
        OwnerNotificationLanguages.All.ShouldBe(
            [OwnerNotificationLanguages.De, OwnerNotificationLanguages.En, OwnerNotificationLanguages.Fr, OwnerNotificationLanguages.It]);
        OwnerNotificationLanguages.Default.ShouldBe(OwnerNotificationLanguages.De);
    }
}
