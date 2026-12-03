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
        var cursor = NotificationCursorRule.Advance(null, AccountId, "120", Created, Polled, MastodonId.IsId);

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

        var cursor = NotificationCursorRule.Advance(stored, AccountId, null, null, Polled, MastodonId.IsId);

        cursor.Id.ShouldBe(stored.Id);
        cursor.LastTs.ShouldBe("120");
        cursor.LastActivityUtc.ShouldBe(Created);
        cursor.LastPolledUtc.ShouldBe(Polled);
    }

    [Test]
    public void A_pass_that_read_nothing_on_a_first_read_leaves_the_cursor_unread()
    {
        var cursor = NotificationCursorRule.Advance(null, AccountId, null, null, Polled, MastodonId.IsId);

        cursor.LastTs.ShouldBeNull();
        cursor.LastActivityUtc.ShouldBeNull();
        cursor.LastPolledUtc.ShouldBe(Polled);
    }

    [Test]
    public void A_newer_id_replaces_the_stored_one()
    {
        var stored = Stored("120", Created.AddDays(-1));

        var cursor = NotificationCursorRule.Advance(stored, AccountId, "121", Created, Polled, MastodonId.IsId);

        cursor.Id.ShouldBe(stored.Id);
        cursor.LastTs.ShouldBe("121");
        cursor.LastActivityUtc.ShouldBe(Created);
    }

    [TestCase("119")]
    [TestCase("99")]
    [TestCase("120")]
    public void An_id_that_is_not_newer_than_the_stored_one_does_not_move_the_cursor_back(string older)
    {
        var stored = Stored("120", Created.AddDays(-1));

        var cursor = NotificationCursorRule.Advance(stored, AccountId, older, Created, Polled, MastodonId.IsId);

        cursor.LastTs.ShouldBe("120");
        cursor.LastActivityUtc.ShouldBe(stored.LastActivityUtc);
        cursor.LastPolledUtc.ShouldBe(Polled);
    }

    [Test]
    public void An_absurdly_high_id_is_accepted_but_the_cursor_stays_monotonic()
    {
        const string Huge = "999999999999999999999999";
        var stored = Stored("120", Created.AddDays(-1));

        var jumped = NotificationCursorRule.Advance(stored, AccountId, Huge, Created, Polled, MastodonId.IsId);
        var afterwards = NotificationCursorRule.Advance(jumped, AccountId, "121", Created, Polled, MastodonId.IsId);

        jumped.LastTs.ShouldBe(Huge);
        afterwards.LastTs.ShouldBe(Huge);
    }

    [TestCase("")]
    [TestCase("abc")]
    [TestCase("0123")]
    public void A_stored_value_that_is_not_an_id_is_replaced_by_the_first_valid_id(string garbage)
    {
        var stored = Stored(garbage, Created.AddDays(-1));

        var cursor = NotificationCursorRule.Advance(stored, AccountId, "5", Created, Polled, MastodonId.IsId);

        cursor.LastTs.ShouldBe("5");
        cursor.LastActivityUtc.ShouldBe(Created);
    }

    [Test]
    public void A_stored_value_the_given_rule_refuses_is_replaced()
    {
        var stored = Stored("120", Created.AddDays(-1));

        var refused = NotificationCursorRule.Advance(stored, AccountId, "5", Created, Polled, id => id != "120");
        var accepted = NotificationCursorRule.Advance(stored, AccountId, "5", Created, Polled, MastodonId.IsId);

        refused.LastTs.ShouldBe("5");
        refused.LastActivityUtc.ShouldBe(Created);
        accepted.LastTs.ShouldBe("120");
    }

    [TestCase("abc")]
    [TestCase("0123")]
    [TestCase("")]
    public void A_new_value_the_given_rule_refuses_never_moves_the_cursor(string notAnId)
    {
        var stored = Stored("120", Created.AddDays(-1));

        var kept = NotificationCursorRule.Advance(stored, AccountId, notAnId, Created, Polled, MastodonId.IsId);
        var first = NotificationCursorRule.Advance(null, AccountId, notAnId, Created, Polled, MastodonId.IsId);

        kept.LastTs.ShouldBe("120");
        kept.LastActivityUtc.ShouldBe(stored.LastActivityUtc);
        first.LastTs.ShouldBeNull();
        first.LastActivityUtc.ShouldBeNull();
    }

    [Test]
    public void The_stored_row_is_not_changed_by_an_advance()
    {
        var stored = Stored("120", Created.AddDays(-1));

        NotificationCursorRule.Advance(stored, AccountId, "121", Created, Polled, MastodonId.IsId);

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

    [Test]
    public void Advance_writes_the_given_conversation_id()
    {
        var stored = Stored("120", Created);
        stored.ConversationId = "chat";

        var cursor = NotificationCursorRule.Advance(stored, AccountId, "121", Created, Polled, MastodonId.IsId, "chat");

        cursor.ConversationId.ShouldBe("chat");
        cursor.Id.ShouldBe(stored.Id);
        cursor.LastTs.ShouldBe("121");
    }

    [Test]
    public void The_default_conversation_id_is_empty()
    {
        NotificationCursorRule.Advance(null, AccountId, "120", Created, Polled, MastodonId.IsId).ConversationId.ShouldBeEmpty();
        NotificationCursorRule.Advance(null, AccountId, "120", Created, Polled, MastodonId.IsId, "chat").ConversationId.ShouldBe("chat");
    }

    private static ChatCursor Stored(string lastTs, DateTime activityUtc) => new()
    {
        Id = Guid.NewGuid(),
        SourceAccountId = AccountId,
        CursorKind = ChatCursorKind.NotificationList,
        LastTs = lastTs,
        LastActivityUtc = activityUtc,
    };
}
