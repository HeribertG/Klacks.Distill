// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class NotificationCursorRuleTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly DateTime Polled = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Created = new(2026, 12, 1, 7, 30, 0, DateTimeKind.Utc);

    [Test]
    public void A_first_advance_creates_a_row_of_the_notification_list_kind_with_empty_conversation_and_thread()
    {
        var cursor = NotificationCursorRule.Advance(null, AccountId, "120", Created, Polled);

        cursor.Id.ShouldNotBe(Guid.Empty);
        cursor.SourceAccountId.ShouldBe(AccountId);
        cursor.CursorKind.ShouldBe(ChatCursorKind.NotificationList);
        cursor.ConversationId.ShouldBeEmpty();
        cursor.ThreadTs.ShouldBeEmpty();
        cursor.LastTs.ShouldBe("120");
        cursor.LastActivityUtc.ShouldBe(Created);
        cursor.LastPolledUtc.ShouldBe(Polled);
    }

    [Test]
    public void A_pass_that_read_nothing_keeps_the_stored_id_and_moves_the_poll_time()
    {
        var stored = Stored("120", Created);

        var cursor = NotificationCursorRule.Advance(stored, AccountId, null, null, Polled);

        cursor.Id.ShouldBe(stored.Id);
        cursor.LastTs.ShouldBe("120");
        cursor.LastActivityUtc.ShouldBe(Created);
        cursor.LastPolledUtc.ShouldBe(Polled);
    }

    [Test]
    public void A_pass_that_read_nothing_on_a_first_read_leaves_the_cursor_unread()
    {
        var cursor = NotificationCursorRule.Advance(null, AccountId, null, null, Polled);

        cursor.LastTs.ShouldBeNull();
        cursor.LastActivityUtc.ShouldBeNull();
        cursor.LastPolledUtc.ShouldBe(Polled);
    }

    [Test]
    public void A_newer_id_replaces_the_stored_one()
    {
        var stored = Stored("120", Created.AddDays(-1));

        var cursor = NotificationCursorRule.Advance(stored, AccountId, "121", Created, Polled);

        cursor.Id.ShouldBe(stored.Id);
        cursor.LastTs.ShouldBe("121");
        cursor.LastActivityUtc.ShouldBe(Created);
    }

    [Test]
    public void The_stored_row_is_not_changed_by_an_advance()
    {
        var stored = Stored("120", Created.AddDays(-1));

        NotificationCursorRule.Advance(stored, AccountId, "121", Created, Polled);

        stored.LastTs.ShouldBe("120");
        stored.LastPolledUtc.ShouldBeNull();
    }

    [TestCase("9", "10", -1)]
    [TestCase("99", "100", -1)]
    [TestCase("10", "9", 1)]
    [TestCase("100", "99", 1)]
    [TestCase("123", "124", -1)]
    [TestCase("124", "123", 1)]
    [TestCase("123", "123", 0)]
    public void CompareIds_orders_by_length_then_text(string left, string right, int expected) =>
        NotificationCursorRule.CompareIds(left, right).ShouldBe(expected);

    private static ChatCursor Stored(string lastTs, DateTime activityUtc) => new()
    {
        Id = Guid.NewGuid(),
        SourceAccountId = AccountId,
        CursorKind = ChatCursorKind.NotificationList,
        LastTs = lastTs,
        LastActivityUtc = activityUtc,
    };
}
