// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class NotificationFirstReadRuleTests
{
    private static readonly DateTime WindowStart = new(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Boundary = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly IComparer<string> IdOrder = Comparer<string>.Create(NotificationCursorRule.CompareIds);

    [Test]
    public void Live_items_win_over_backlog_up_to_the_cap()
    {
        var items = new[] { Item("1", Boundary.AddDays(-2)), Item("2", Boundary.AddDays(-1)), Item("3", Boundary.AddHours(1)), Item("4", Boundary.AddHours(2)) };

        var (taken, skipped) = NotificationFirstReadRule.Select(
            items, windowStart: WindowStart, boundary: Boundary, backlogBudget: 10, cap: 3, idOrder: IdOrder);

        taken.Select(item => item.Id).ShouldBe(["2", "3", "4"]);
        skipped.ShouldBe(1);
    }

    [Test]
    public void Backlog_is_limited_by_the_budget()
    {
        var items = new[] { Item("1", Boundary.AddDays(-3)), Item("2", Boundary.AddDays(-2)), Item("3", Boundary.AddDays(-1)), Item("4", Boundary.AddHours(1)) };

        var (taken, skipped) = NotificationFirstReadRule.Select(
            items, windowStart: WindowStart, boundary: Boundary, backlogBudget: 1, cap: 50, idOrder: IdOrder);

        taken.Select(item => item.Id).ShouldBe(["3", "4"]);
        skipped.ShouldBe(2);
    }

    [Test]
    public void Items_before_the_window_are_neither_taken_nor_counted()
    {
        var items = new[] { Item("1", WindowStart.AddDays(-1)), Item("2", WindowStart.AddHours(1)), Item("3", Boundary.AddHours(1)) };

        var (taken, skipped) = NotificationFirstReadRule.Select(
            items, windowStart: WindowStart, boundary: Boundary, backlogBudget: 0, cap: 50, idOrder: IdOrder);

        taken.Select(item => item.Id).ShouldBe(["3"]);
        skipped.ShouldBe(1);
    }

    [Test]
    public void The_result_is_ordered_by_the_given_id_order()
    {
        var items = new[] { Item("9", Boundary.AddDays(-1)), Item("10", Boundary.AddHours(1)), Item("100", Boundary.AddHours(2)) };

        var (byNumber, _) = NotificationFirstReadRule.Select(
            items, windowStart: WindowStart, boundary: Boundary, backlogBudget: 5, cap: 50, idOrder: IdOrder);
        var (byText, _) = NotificationFirstReadRule.Select(
            items, windowStart: WindowStart, boundary: Boundary, backlogBudget: 5, cap: 50, idOrder: StringComparer.Ordinal);

        byNumber.Select(item => item.Id).ShouldBe(["9", "10", "100"]);
        byText.Select(item => item.Id).ShouldBe(["10", "100", "9"]);
    }

    private static AddressedNotification Item(string id, DateTime createdUtc) =>
        new(id, id, NetworkNotificationKind.Mention, "sender", "sender@example", "text", createdUtc, false, null);
}
