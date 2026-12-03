// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Misskey reader against the in-memory server behind the real guard: first read (window, three pages, selection), later reads
/// on a server that answers oldest first and on one that answers newest first, the per-pass cap, the chat history as a second cursor
/// row next to the notification row, identity by note, errors, the time limit and the re-read of a stored note or chat message.
/// Failing paths also check the log for content.
/// </summary>
[TestFixture]
public class MisskeyChatReaderTests
{
    private const string Host = "misskey.example";
    private const string Token = "abcdefghij0123456789ABCDEFGHIJ01";
    private const string OwnId = MisskeyTestJson.OwnUserId;
    private const string TextMarker = "note-text-marker-7c2a";
    private const int Cap = MisskeyDefaults.MaxNewMessagesPerPass;
    private const int PageSize = MisskeyDefaults.PageSize;

    private static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("77777777-7777-7777-7777-777777777777");
    private static readonly IReadOnlySet<string> NoIds = new HashSet<string>(StringComparer.Ordinal);

    private FakeMisskeyServer _server = null!;
    private LogCapture _logs = null!;
    private MisskeyChatReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _server = new FakeMisskeyServer();
        _logs = new LogCapture();
        _reader = CreateReader();
    }

    [TearDown]
    public void TearDown() => _server.Dispose();

    [Test]
    public async Task A_first_read_takes_the_newest_addressed_items_and_reports_the_backlog_walked()
    {
        AddRange(1, 5, _ => Now.AddDays(-8));
        AddRange(6, 30, n => Now.AddHours(-100).AddMinutes(n));

        var result = await FetchAsync(Account());

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, Cap).Select(NoteExternalId).ToList());
        result.Messages.ShouldAllBe(message => message.Platform == MessagePlatform.Misskey && message.Subject == string.Empty);
        result.SkippedFirstRun.ShouldBe(5);
        result.BacklogWalked.ShouldBeTrue();
        result.LastError.ShouldBeNull();
        NotificationRow(result).LastTs.ShouldBe(Id(30));
        _server.ListRequests.Count.ShouldBe(1);
        _server.ListRequests[0].Body.ShouldNotContain("sinceId");
        _server.ListRequests[0].Body.ShouldNotContain("untilId");
        _server.ChatRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_first_read_pages_with_until_id_and_stops_at_three_pages()
    {
        AddRange(1, 200, n => Now.AddHours(-100).AddMinutes(n));

        var result = await FetchAsync(Account());

        _server.ListRequests.Select(request => UntilOf(request)).ShouldBe([null, Id(151), Id(101)]);
        _server.ListRequests.ShouldAllBe(request => SinceOf(request) == null);
        result.BacklogWalked.ShouldBeFalse();
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(181, Cap).Select(NoteExternalId).ToList());
        result.SkippedFirstRun.ShouldBe(3 * PageSize - Cap);
        NotificationRow(result).LastTs.ShouldBe(Id(200));
    }

    [Test]
    public async Task A_first_read_ended_by_an_error_writes_no_notification_cursor()
    {
        AddRange(1, 80, n => Now.AddHours(-3).AddMinutes(n));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.Json(Page(Enumerable.Range(31, PageSize).Reverse())));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));

        var result = await FetchAsync(Account());

        result.LastError.ShouldBe(SourceAccountErrors.MisskeyUnavailable);
        result.Cursors.ShouldBeEmpty();
        result.BacklogWalked.ShouldBeFalse();
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(61, Cap).Select(NoteExternalId).ToList());
        _server.ChatRequests.ShouldBeEmpty();
        LogShowsNoContent();
    }

    [Test]
    public async Task The_list_is_read_with_since_id_oldest_first()
    {
        AddRange(1, 13, n => Now.AddHours(-2).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        _server.ListRequests.Select(request => SinceOf(request)).ShouldBe([Id(10), Id(13)]);
        _server.ListRequests.ShouldAllBe(request => UntilOf(request) == null);
        result.Messages.Select(message => message.ExternalId).ShouldBe([NoteExternalId(11), NoteExternalId(12), NoteExternalId(13)]);
        NotificationRow(result).LastTs.ShouldBe(Id(13));
        result.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_short_non_empty_page_is_not_the_end()
    {
        AddRange(11, 16, n => Now.AddHours(-2).AddMinutes(n));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.Json(Page(Enumerable.Range(11, 3))));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        _server.ListRequests.Select(request => SinceOf(request)).ShouldBe([Id(10), Id(13), Id(16)]);
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, 6).Select(NoteExternalId).ToList());
        NotificationRow(result).LastTs.ShouldBe(Id(16));
    }

    [Test]
    public async Task An_empty_page_ends_the_walk()
    {
        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        _server.ListRequests.Count.ShouldBe(1);
        _server.ChatRequests.Count.ShouldBe(1);
        result.Messages.ShouldBeEmpty();
        NotificationRow(result).LastTs.ShouldBe(Id(10));
        NotificationRow(result).LastPolledUtc.ShouldBe(Now);
        result.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_descending_server_is_walked_down_between_since_and_until()
    {
        _server.Ascending = false;
        AddRange(1, 80, n => Now.AddHours(-3).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        _server.ListRequests.Select(request => SinceOf(request)).ShouldBe([Id(10), Id(10), Id(10)]);
        _server.ListRequests.Select(request => UntilOf(request)).ShouldBe([null, Id(31), Id(11)]);
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, Cap).Select(NoteExternalId).ToList());
        result.SkippedFirstRun.ShouldBe(0);
        NotificationRow(result).LastTs.ShouldBe(Id(30));
        result.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_descending_walk_that_does_not_reach_the_end_in_three_pages_is_a_first_read_and_never_skips_past_unread_items()
    {
        _server.Ascending = false;
        AddRange(1, 200, n => Now.AddHours(-100).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        _server.ListRequests.Count.ShouldBe(MisskeyDefaults.MaxListPages);
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(181, Cap).Select(NoteExternalId).ToList());
        (result.Messages.Count + result.SkippedFirstRun).ShouldBe(3 * PageSize);
        NotificationRow(result).LastTs.ShouldBe(Id(200));
        result.BacklogWalked.ShouldBeFalse();
    }

    [Test]
    public async Task A_single_item_answer_is_walked_with_since_and_until_because_its_order_is_unknown()
    {
        _server.Ascending = false;
        AddRange(11, 11, n => Now.AddHours(-2));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        _server.ListRequests.Select(request => UntilOf(request)).ShouldBe([null, Id(11)]);
        result.Messages.Select(message => message.ExternalId).ShouldBe([NoteExternalId(11)]);
        NotificationRow(result).LastTs.ShouldBe(Id(11));
    }

    [Test]
    public async Task A_page_out_of_order_is_sorted_before_use()
    {
        AddRange(1, 3, n => Now.AddHours(-2).AddMinutes(n));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.Json(Page([2, 3, 1])));

        var result = await FetchAsync(Account());

        result.Messages.Select(message => message.ExternalId).ShouldBe([NoteExternalId(1), NoteExternalId(2), NoteExternalId(3)]);
        NotificationRow(result).LastTs.ShouldBe(Id(3));
        _server.ListRequests.Select(request => UntilOf(request)).ShouldBe([null, Id(1)]);
    }

    [Test]
    public async Task A_later_page_that_is_not_oldest_first_is_not_used_and_the_cursor_stays_before_it()
    {
        AddRange(11, 14, n => Now.AddHours(-2).AddMinutes(n));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.Json(Page([11, 12])));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.Json(Page([14, 13])));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([NoteExternalId(11), NoteExternalId(12)]);
        NotificationRow(result).LastTs.ShouldBe(Id(12));
        result.LastError.ShouldBeNull();
    }

    [Test]
    public async Task Chat_and_notifications_share_one_backlog_budget_on_a_first_read()
    {
        AddRange(1, 10, n => Now.AddHours(-5).AddMinutes(n));
        for (var n = 1; n <= 10; n++)
        {
            _server.AddChat(ChatNode(n, Now.AddHours(-4).AddMinutes(n)));
        }

        var result = await FetchAsync(Account(backlogTaken: SlackDefaults.FirstRunBacklogMessages - 15));

        result.Messages.Select(message => message.ExternalId).ShouldBe(
            Enumerable.Range(1, 10).Select(NoteExternalId).Concat(Enumerable.Range(6, 5).Select(ChatExternalId)).ToList());
        result.SkippedFirstRun.ShouldBe(5);
        ChatRow(result).LastTs.ShouldBe(ChatId(10));
        NotificationRow(result).LastTs.ShouldBe(Id(10));
    }

    [Test]
    public async Task At_most_twenty_messages_are_taken_and_the_rest_stays_for_the_next_pass_in_order()
    {
        AddRange(11, 40, n => Now.AddHours(-2).AddMinutes(n));

        var first = await FetchAsync(Account(), [Cursor(Id(10))]);

        first.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, Cap).Select(NoteExternalId).ToList());
        NotificationRow(first).LastTs.ShouldBe(Id(30));
        _server.ListRequests.Count.ShouldBe(1);
        _server.ChatRequests.ShouldBeEmpty();

        var known = first.Messages.Select(message => message.ExternalId).ToHashSet(StringComparer.Ordinal);
        var second = await FetchAsync(Account(), first.Cursors, known: known);

        second.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(31, 10).Select(NoteExternalId).ToList());
        NotificationRow(second).LastTs.ShouldBe(Id(40));
    }

    [Test]
    public async Task A_failure_midway_keeps_the_cursor_before_it()
    {
        AddRange(11, 15, n => Now.AddHours(-2).AddMinutes(n));
        for (var n = 16; n <= 60; n++)
        {
            _server.Add(Notification(n, Now.AddHours(-1).AddSeconds(n), userId: OwnId));
        }

        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.Json(Page(Enumerable.Range(11, 50), ownFrom: 16)));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.WithStatus(HttpStatusCode.BadGateway));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, 5).Select(NoteExternalId).ToList());
        NotificationRow(result).LastTs.ShouldBe(Id(60));
        result.LastError.ShouldBe(SourceAccountErrors.MisskeyUnavailable);
        _server.ChatRequests.ShouldBeEmpty();
        LogShowsNoContent();
    }

    [Test]
    public async Task At_most_twenty_four_requests_are_made_in_one_pass()
    {
        AddRange(1, 5, n => Now.AddHours(-3).AddMinutes(n));
        for (var n = 6; n <= 300; n++)
        {
            _server.Add(Notification(n, Now.AddHours(-2).AddSeconds(n), userId: OwnId));
        }

        await FetchAsync(Account());

        _server.Handler.Requests.Count.ShouldBeLessThanOrEqualTo(24);
        _server.ListRequests.Count.ShouldBe(MisskeyDefaults.MaxListPages);
        _server.ChatRequests.Count.ShouldBe(1);
        _server.Handler.Requests.ShouldAllBe(request =>
            request.HttpMethod == HttpMethod.Post && (request.Path == FakeMisskeyServer.ListPath || request.Path == FakeMisskeyServer.ChatPath));
    }

    [Test]
    public async Task Chat_messages_from_others_above_the_chat_cursor_become_direct_messages()
    {
        _server.AddChat(ChatNode(4, Now.AddHours(-3)));
        _server.AddChat(ChatNode(7, Now.AddHours(-1), fromUserId: "9y0ccccccc"));
        _server.AddChat(ChatNode(6, Now.AddHours(-2)));

        var result = await FetchAsync(Account(), [Cursor(Id(10)), ChatCursor(ChatId(5))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ChatExternalId(6), ChatExternalId(7)]);
        result.Messages.ShouldAllBe(message => message.ChatContext == ChatContext.DirectMessage);
        ChatRow(result).LastTs.ShouldBe(ChatId(7));
        ChatRow(result).LastActivityUtc.ShouldBe(Now.AddHours(-1));
        NotificationRow(result).LastTs.ShouldBe(Id(10));
        var body = _server.ChatRequests.Single().Body;
        body.ShouldBe("""{"limit":20,"room":false}""");
    }

    [Test]
    public async Task Own_and_room_messages_are_ignored()
    {
        _server.AddChat(ChatNode(8, Now.AddHours(-1), fromUserId: OwnId));
        _server.AddChat(ChatNode(9, Now.AddHours(-1), toRoomId: "9r0ddddddd"));

        var result = await FetchAsync(Account(), [Cursor(Id(10)), ChatCursor(ChatId(5))]);

        result.Messages.ShouldBeEmpty();
        ChatRow(result).LastTs.ShouldBe(ChatId(9));
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.Unauthorized)]
    public async Task A_chat_500_403_or_404_skips_only_the_chat_part(HttpStatusCode status)
    {
        AddRange(11, 12, n => Now.AddHours(-2).AddMinutes(n));
        _server.Handler.On(FakeMisskeyServer.ChatPath, _ => FakeHttpAnswer.WithStatus(status));
        var chatRow = ChatCursor(ChatId(5));

        var result = await FetchAsync(Account(), [Cursor(Id(10)), chatRow]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([NoteExternalId(11), NoteExternalId(12)]);
        result.LastError.ShouldBeNull();
        result.SignInRequired.ShouldBeFalse();
        ChatRow(result).ShouldBeSameAs(chatRow);
        NotificationRow(result).LastTs.ShouldBe(Id(12));
        LogShowsNoContent();
    }

    [Test]
    public async Task A_chat_failure_on_an_account_without_a_chat_row_writes_none()
    {
        _server.Handler.On(FakeMisskeyServer.ChatPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Cursors.Count.ShouldBe(1);
        NotificationRow(result).LastTs.ShouldBe(Id(10));
    }

    [Test]
    public async Task The_chat_cursor_is_a_second_row_and_the_notification_cursor_is_untouched_by_it()
    {
        AddRange(11, 11, _ => Now.AddHours(-2));
        _server.AddChat(ChatNode(6, Now.AddHours(-1)));
        var foreign = new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.Conversation, ConversationId = "other",
            ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = "1", LastPolledUtc = Now.AddDays(-1),
        };
        var notificationRow = Cursor(Id(10));
        var chatRow = ChatCursor(ChatId(5));

        var result = await FetchAsync(Account(), [foreign, notificationRow, chatRow]);

        result.Cursors.Count.ShouldBe(3);
        result.Cursors.ShouldContain(foreign);
        NotificationRow(result).Id.ShouldBe(notificationRow.Id);
        NotificationRow(result).LastTs.ShouldBe(Id(11));
        ChatRow(result).Id.ShouldBe(chatRow.Id);
        ChatRow(result).LastTs.ShouldBe(ChatId(6));
        ChatRow(result).CursorKind.ShouldBe(ChatCursorKind.NotificationList);
    }

    [Test]
    public async Task A_chat_first_read_after_a_later_notification_read_uses_the_window()
    {
        _server.AddChat(ChatNode(3, Now.AddDays(-8)));
        _server.AddChat(ChatNode(4, Now.AddHours(-3)));
        _server.AddChat(ChatNode(5, Now.AddHours(-1)));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ChatExternalId(4), ChatExternalId(5)]);
        ChatRow(result).LastTs.ShouldBe(ChatId(5));
        ChatRow(result).ConversationId.ShouldBe(MisskeyDefaults.ChatCursorKey);
    }

    [Test]
    public async Task Only_the_newest_message_per_partner_is_seen()
    {
        _server.AddChat(ChatNode(9, Now.AddHours(-1)));

        var result = await FetchAsync(Account(), [Cursor(Id(10)), ChatCursor(ChatId(5))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ChatExternalId(9)]);
        _server.ChatRequests.Count.ShouldBe(1);
        _server.Handler.Requests.ShouldNotContain(request => request.Path.Contains("timeline", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_note_from_two_notifications_gives_one_message_with_the_strongest_context()
    {
        _server.Add(Notification(11, Now.AddHours(-2), note: 50));
        _server.Add(Notification(12, Now.AddHours(-1), type: "reply", note: 50));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        var message = result.Messages.ShouldHaveSingleItem();
        message.ExternalId.ShouldBe(NoteExternalId(50));
        message.ChatContext.ShouldBe(ChatContext.Reply);
        NotificationRow(result).LastTs.ShouldBe(Id(12));
    }

    [Test]
    public async Task A_known_external_id_is_skipped_without_a_message()
    {
        AddRange(11, 12, n => Now.AddHours(-2).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))], known: new HashSet<string>(StringComparer.Ordinal) { NoteExternalId(11) });

        result.Messages.Select(message => message.ExternalId).ShouldBe([NoteExternalId(12)]);
        NotificationRow(result).LastTs.ShouldBe(Id(12));
    }

    [Test]
    public async Task A_401_on_the_list_is_sign_in_required_and_moves_nothing()
    {
        AddRange(11, 12, n => Now.AddHours(-2).AddMinutes(n));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.WithStatus(HttpStatusCode.Unauthorized));
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(Account(), cursors);

        result.SignInRequired.ShouldBeTrue();
        result.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
        _server.ChatRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_403_is_misskey_unavailable()
    {
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.WithStatus(HttpStatusCode.Forbidden));
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(Account(), cursors);

        result.LastError.ShouldBe(SourceAccountErrors.MisskeyUnavailable);
        result.SignInRequired.ShouldBeFalse();
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
    }

    [Test]
    public async Task A_429_writes_rate_limited_and_keeps_what_was_read()
    {
        AddRange(11, 13, n => Now.AddHours(-2).AddMinutes(n));
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.Json(Page(Enumerable.Range(11, 3))));
        _server.Handler.Enqueue(
            FakeMisskeyServer.ListPath,
            FakeHttpAnswer.WithStatus(HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "30" }));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.LastError.ShouldBe(SourceAccountErrors.MisskeyRateLimited);
        result.Messages.Select(message => message.ExternalId).ShouldBe([NoteExternalId(11), NoteExternalId(12), NoteExternalId(13)]);
        NotificationRow(result).LastTs.ShouldBe(Id(13));
        _server.ChatRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_time_limit_keeps_what_was_read_and_writes_time_limit()
    {
        AddRange(11, 13, n => Now.AddHours(-2).AddMinutes(n));
        using var cancellation = new CancellationTokenSource();
        _server.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.Json(Page(Enumerable.Range(11, 3))));
        _server.Handler.On(FakeMisskeyServer.ListPath, _ =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        var result = await FetchAsync(Account(), [Cursor(Id(10))], cancellation.Token);

        result.LastError.ShouldBe(SourceAccountErrors.MisskeyTimeLimit);
        result.Messages.Count.ShouldBe(3);
        NotificationRow(result).LastTs.ShouldBe(Id(13));
    }

    [Test]
    public async Task A_time_limit_in_the_chat_part_still_reports_a_first_read_with_a_complete_notification_walk_as_walked()
    {
        AddRange(11, 13, n => Now.AddHours(-2).AddMinutes(n));
        using var cancellation = new CancellationTokenSource();
        _server.Handler.On(FakeMisskeyServer.ChatPath, _ =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        var result = await FetchAsync(Account(), cancellationToken: cancellation.Token);

        result.LastError.ShouldBe(SourceAccountErrors.MisskeyTimeLimit);
        result.BacklogWalked.ShouldBeTrue();
        result.Messages.Count.ShouldBe(3);
    }

    [Test]
    public async Task A_time_limit_in_the_notification_part_never_reports_the_backlog_as_walked()
    {
        AddRange(11, 13, n => Now.AddHours(-2).AddMinutes(n));
        using var cancellation = new CancellationTokenSource();
        _server.Handler.On(FakeMisskeyServer.ListPath, _ =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        var result = await FetchAsync(Account(), cancellationToken: cancellation.Token);

        result.LastError.ShouldBe(SourceAccountErrors.MisskeyTimeLimit);
        result.BacklogWalked.ShouldBeFalse();
    }

    [Test]
    public async Task A_cancellation_before_anything_was_read_keeps_the_cursors_and_writes_the_time_limit()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var cursors = new[] { Cursor(Id(10)), ChatCursor(ChatId(5)) };

        var result = await FetchAsync(Account(), cursors, cancellation.Token);

        result.Messages.ShouldBeEmpty();
        result.LastError.ShouldBe(SourceAccountErrors.MisskeyTimeLimit);
        result.Cursors.ShouldBe(cursors);
        _server.Handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_stored_host_that_is_not_normalised_sends_nothing()
    {
        var account = Account();
        account.Host = "Misskey.Example";
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(account, cursors);

        result.LastError.ShouldBe(SourceAccountErrors.MisskeyUnavailable);
        result.Cursors.ShouldBe(cursors);
        _server.Handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_without_a_valid_own_id_sends_nothing()
    {
        var account = Account();
        account.ExternalUserId = string.Empty;

        var result = await FetchAsync(account, [Cursor(Id(10))]);

        result.LastError.ShouldBe(SourceAccountErrors.MisskeyUnavailable);
        _server.Handler.Requests.ShouldBeEmpty();
        (await _reader.FetchStoredAsync(account, Credential(), StoredRef(NoteExternalId(5)), NoIds, CancellationToken.None))
            .Status.ShouldBe(ChatStoredStatus.Failed);
        _server.Handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_notify_only_account_gets_the_preview_and_no_full_text()
    {
        AddRange(11, 11, _ => Now.AddHours(-2));

        var result = await FetchAsync(Account(SourceProcessingMode.NotifyOnly, previewEnabled: false), [Cursor(Id(10))]);

        result.Messages.ShouldHaveSingleItem().BodyText.ShouldBeEmpty();
    }

    [Test]
    public async Task A_waiting_note_is_read_again_by_notes_show()
    {
        _server.Handler.OnJson(FakeMisskeyServer.NotePath, MisskeyTestJson.NoteNode(NoteId(5), text: "Hello " + TextMarker).ToJsonString());
        var stored = StoredRef(NoteExternalId(5));

        var fetch = await _reader.FetchStoredAsync(Account(), Credential(), stored, NoIds, CancellationToken.None);

        fetch.Status.ShouldBe(ChatStoredStatus.Found);
        fetch.Message!.ExternalId.ShouldBe(NoteExternalId(5));
        fetch.Message.ChatContext.ShouldBe(ChatContext.Reply);
        fetch.Message.ReceivedUtc.ShouldBe(stored.ReceivedUtc);
        fetch.Message.BodyText.ShouldContain(TextMarker);
        fetch.Message.Platform.ShouldBe(MessagePlatform.Misskey);
        _server.Handler.RequestsFor(FakeMisskeyServer.NotePath).Single().Body.ShouldBe($$"""{"noteId":"{{NoteId(5)}}"}""");
        _server.Handler.RequestsFor(FakeMisskeyServer.NotePath).Single().AuthorizationParameter.ShouldBe(Token);
    }

    [Test]
    public async Task A_waiting_chat_message_is_read_again_by_chat_messages_show()
    {
        _server.Handler.OnJson(FakeMisskeyServer.MessagePath, ChatNode(6, Now.AddHours(-1)).ToJsonString());
        var stored = StoredRef(ChatExternalId(6), ChatContext.DirectMessage);

        var fetch = await _reader.FetchStoredAsync(Account(), Credential(), stored, NoIds, CancellationToken.None);

        fetch.Status.ShouldBe(ChatStoredStatus.Found);
        fetch.Message!.ExternalId.ShouldBe(ChatExternalId(6));
        fetch.Message.ChatContext.ShouldBe(ChatContext.DirectMessage);
        _server.Handler.RequestsFor(FakeMisskeyServer.MessagePath).Single().Body.ShouldBe($$"""{"messageId":"{{ChatId(6)}}"}""");
        _server.Handler.RequestsFor(FakeMisskeyServer.NotePath).ShouldBeEmpty();
    }

    [TestCase(HttpStatusCode.BadRequest, ChatStoredStatus.Failed)]
    [TestCase(HttpStatusCode.NotFound, ChatStoredStatus.Failed)]
    [TestCase(HttpStatusCode.InternalServerError, ChatStoredStatus.Failed)]
    [TestCase(HttpStatusCode.Unauthorized, ChatStoredStatus.SignInRequired)]
    [TestCase(HttpStatusCode.TooManyRequests, ChatStoredStatus.Unavailable)]
    public async Task A_400_on_a_reread_is_failed(HttpStatusCode status, ChatStoredStatus expected)
    {
        _server.Handler.On(FakeMisskeyServer.NotePath, _ => FakeHttpAnswer.WithStatus(status));

        var fetch = await _reader.FetchStoredAsync(Account(), Credential(), StoredRef(NoteExternalId(5)), NoIds, CancellationToken.None);

        fetch.Status.ShouldBe(expected);
        LogShowsNoContent();
    }

    [TestCase("note:short")]
    [TestCase("chat:")]
    [TestCase("9n00000005")]
    [TestCase("post:9n00000005")]
    public async Task A_malformed_external_id_is_failed_without_a_request(string externalId)
    {
        var fetch = await _reader.FetchStoredAsync(Account(), Credential(), StoredRef(externalId), NoIds, CancellationToken.None);

        fetch.Status.ShouldBe(ChatStoredStatus.Failed);
        _server.Handler.Requests.ShouldBeEmpty();
    }

    private void LogShowsNoContent()
    {
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(TextMarker);
        logged.ShouldNotContain(NoteId(11));
        logged.ShouldNotContain(Id(11));
        logged.ShouldNotContain("alice");
    }

    private static string Id(int number) => "9a" + number.ToString("D8", CultureInfo.InvariantCulture);

    private static string NoteId(int number) => "9n" + number.ToString("D8", CultureInfo.InvariantCulture);

    private static string ChatId(int number) => "9c" + number.ToString("D8", CultureInfo.InvariantCulture);

    private static string NoteExternalId(int number) => MisskeyExternalId.ForNote(NoteId(number));

    private static string ChatExternalId(int number) => MisskeyExternalId.ForChat(ChatId(number));

    private static string Iso(DateTime utc) => utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static string? SinceOf(FakeHttpRequest request) => BodyValue(request, "sinceId");

    private static string? UntilOf(FakeHttpRequest request) => BodyValue(request, "untilId");

    private static string? BodyValue(FakeHttpRequest request, string key) =>
        JsonNode.Parse(request.Body)![key]?.GetValue<string>();

    private static JsonObject Notification(
        int number, DateTime created, string type = "mention", int? note = null, string userId = MisskeyTestJson.SenderId) =>
        MisskeyTestJson.NotificationNode(
            Id(number),
            type,
            MisskeyTestJson.NoteNode(NoteId(note ?? number), text: $"Hello {number} {TextMarker}", userId: userId, created: Iso(created)),
            Iso(created));

    private static JsonObject ChatNode(
        int number, DateTime created, string fromUserId = MisskeyTestJson.SenderId, string? toRoomId = null) =>
        MisskeyTestJson.ChatMessageNode(ChatId(number), fromUserId, $"Chat {number} {TextMarker}", toRoomId, created: Iso(created));

    private static string Page(IEnumerable<int> numbers, int? ownFrom = null) =>
        MisskeyTestJson.List(numbers
            .Select(n => (JsonNode)Notification(
                n, Now.AddHours(-2).AddMinutes(n), userId: ownFrom is { } from && n >= from ? OwnId : MisskeyTestJson.SenderId))
            .ToArray());

    private void AddRange(int from, int to, Func<int, DateTime> created)
    {
        for (var number = from; number <= to; number++)
        {
            _server.Add(Notification(number, created(number)));
        }
    }

    private static SourceAccount Account(
        SourceProcessingMode mode = SourceProcessingMode.Distill, bool previewEnabled = true, int backlogTaken = 0) => new()
    {
        Id = AccountId, Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, Host = Host, UseSsl = true,
        Port = NetworkDefaults.HttpsPort, ExternalUserId = OwnId, UserName = "owner", ProcessingMode = mode,
        NotifyPreviewEnabled = previewEnabled, CreatedUtc = Now, IncludeBotMessages = true, ProtectedSecret = "protected",
        ChatBacklogTaken = backlogTaken,
    };

    private static MailboxCredential Credential() => MailboxCredential.AccessToken(Token);

    private static ChatCursor Cursor(string lastId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.NotificationList, ConversationId = string.Empty,
        ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = lastId, LastActivityUtc = Now.AddDays(-1),
        LastPolledUtc = Now.AddMinutes(-5),
    };

    private static ChatCursor ChatCursor(string lastId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.NotificationList,
        ConversationId = MisskeyDefaults.ChatCursorKey, ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = lastId,
        LastActivityUtc = Now.AddDays(-1), LastPolledUtc = Now.AddMinutes(-5),
    };

    private static ChatCursor NotificationRow(ChatFetchResult result) =>
        result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.NotificationList && cursor.ConversationId.Length == 0);

    private static ChatCursor ChatRow(ChatFetchResult result) =>
        result.Cursors.Single(cursor =>
            cursor.CursorKind == ChatCursorKind.NotificationList
            && string.Equals(cursor.ConversationId, MisskeyDefaults.ChatCursorKey, StringComparison.Ordinal));

    private static MessageRef StoredRef(string externalId, ChatContext context = ChatContext.Reply) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, ExternalId = externalId, Platform = MessagePlatform.Misskey,
        Subject = string.Empty, ChatContext = context, ReceivedUtc = Now.AddHours(-3),
    };

    private Task<ChatFetchResult> FetchAsync(
        SourceAccount account, IReadOnlyList<ChatCursor>? cursors = null, CancellationToken cancellationToken = default,
        IReadOnlySet<string>? known = null) =>
        _reader.FetchNewAsync(
            account, Credential(), SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode), cursors ?? [], known ?? NoIds,
            NoIds, cancellationToken);

    private MisskeyChatReader CreateReader()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var guard = new ReadOnlyRequestGuardHandler(MisskeyApiPaths.AllowList, MisskeyApiPaths.NoQueryKeys) { InnerHandler = _server.Handler };
            var http = new HttpClient(guard, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, MisskeyApiConstants.ClientOptions);
            return http;
        });
        var client = new MisskeyApiClient(factory, MisskeyApiConstants.ClientOptions, new CapturingLogger<MisskeyApiClient>(_logs));
        return new MisskeyChatReader(client, new FixedClock(Now), new CapturingLogger<MisskeyChatReader>(_logs));
    }
}
