// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The read context a notification-list pass starts from: the stored cursor row and its id (only when the provider's id rule accepts
/// it), the backlog boundary and budget, the read mode and the window start (never before the retention floor).
/// </summary>
[TestFixture]
public class NotificationReadContextTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_valid_stored_id_makes_a_later_read()
    {
        var cursor = Cursor("5001");

        var context = NotificationReadContext.Create(Account(), SourceProcessingMode.Distill, [cursor], Now, HackerNewsId.IsItemId);

        context.Stored.ShouldBeSameAs(cursor);
        context.StoredId.ShouldBe("5001");
        context.IsFirstRead.ShouldBeFalse();
        context.ReadMode.ShouldBe(NotificationReadMode.Text);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("abc")]
    [TestCase("0")]
    public void An_invalid_or_missing_stored_id_makes_a_first_read(string? lastTs)
    {
        var cursors = lastTs is null ? Array.Empty<ChatCursor>() : [Cursor(lastTs)];

        var context = NotificationReadContext.Create(Account(), SourceProcessingMode.Distill, cursors, Now, HackerNewsId.IsItemId);

        context.StoredId.ShouldBeNull();
        context.IsFirstRead.ShouldBeTrue();
    }

    [Test]
    public void A_cursor_of_another_kind_is_not_the_stored_row()
    {
        var other = Cursor("5001");
        other.CursorKind = ChatCursorKind.Conversation;

        NotificationReadContext.Create(Account(), SourceProcessingMode.Distill, [other], Now, HackerNewsId.IsItemId).Stored.ShouldBeNull();
    }

    [Test]
    public void Only_the_row_with_an_empty_conversation_id_is_the_notification_cursor()
    {
        var chat = Cursor("9001");
        chat.ConversationId = "chat";
        var notifications = Cursor("5001");

        var context = NotificationReadContext.Create(
            Account(), SourceProcessingMode.Distill, [chat, notifications], Now, HackerNewsId.IsItemId);
        var chatOnly = NotificationReadContext.Create(Account(), SourceProcessingMode.Distill, [chat], Now, HackerNewsId.IsItemId);

        context.Stored.ShouldBeSameAs(notifications);
        context.StoredId.ShouldBe("5001");
        chatOnly.Stored.ShouldBeNull();
        chatOnly.IsFirstRead.ShouldBeTrue();
    }

    [Test]
    public void The_boundary_budget_and_window_follow_the_backlog_and_the_floor()
    {
        var account = Account();

        var context = NotificationReadContext.Create(account, SourceProcessingMode.Distill, [], Now, HackerNewsId.IsItemId);

        context.Boundary.ShouldBe(ChatBacklog.BoundaryOf(account, Now));
        context.BacklogBudget.ShouldBe(ChatBacklog.Remaining(account, Now));
        var floor = RetentionFloor.Of(Now, PipelineDefaults.NoteRetentionDays);
        context.WindowStart.ShouldBe(RetentionFloor.NoEarlierThan(
            context.BacklogBudget > 0 ? ChatBacklog.WindowStart(context.Boundary) : context.Boundary, floor));
        context.WindowStart.ShouldBeGreaterThanOrEqualTo(floor);
    }

    [Test]
    public void A_notify_only_pass_reads_a_preview_or_nothing()
    {
        NotificationReadContext.Create(Account(preview: true), SourceProcessingMode.NotifyOnly, [], Now, HackerNewsId.IsItemId)
            .ReadMode.ShouldBe(NotificationReadMode.Preview);
        NotificationReadContext.Create(Account(preview: false), SourceProcessingMode.NotifyOnly, [], Now, HackerNewsId.IsItemId)
            .ReadMode.ShouldBe(NotificationReadMode.None);
    }

    [Test]
    public void Its_string_form_holds_no_stored_id()
    {
        NotificationReadContext.Create(Account(), SourceProcessingMode.Distill, [Cursor("7771234567")], Now, HackerNewsId.IsItemId)
            .ToString().ShouldNotContain("7771234567");
    }

    private static SourceAccount Account(bool preview = true) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile, ProcessingMode = SourceProcessingMode.Distill,
        NotifyPreviewEnabled = preview, CreatedUtc = Now.AddDays(-2),
    };

    private static ChatCursor Cursor(string lastTs) => new() { CursorKind = ChatCursorKind.NotificationList, LastTs = lastTs };
}
