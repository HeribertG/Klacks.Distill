// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Mastodon reader against the in-memory instance: first read (walk back, newest fifty, three pages), later reads (min_id, order,
/// cap, paging), the cursor rule (newest valid id seen when the pass ended normally, newest id handled when the cap or a limit ended it),
/// classification, modes, errors and the re-read of one stored message. Every failing path also checks the log for content.
/// </summary>
[TestFixture]
public class MastodonChatReaderTests
{
    private const string Host = "social.example";
    private const string OwnId = "109";
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string TextMarker = "message-text-marker-7b8c";
    private const string ListPath = FakeMastodonServer.ListPath;
    private const int IdBase = 10000;
    private const int StatusBase = 50000;
    private const int PageSize = MastodonDefaults.PageLimit;
    private const int PassCap = MastodonDefaults.MaxNewMessagesPerPass;
    private const int TwoMegabytes = 2 * 1024 * 1024;

    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly IReadOnlySet<string> NoIds = new HashSet<string>(StringComparer.Ordinal);

    private FakeMastodonServer _server = null!;
    private LogCapture _logs = null!;
    private MastodonChatReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _server = new FakeMastodonServer();
        _logs = new LogCapture();
        _reader = CreateReader(_server);
    }

    [TearDown]
    public void TearDown() => _server.Dispose();

    [Test]
    public async Task A_first_read_walks_back_to_the_window_start_and_reports_the_backlog_walked()
    {
        AddRange(1, 5, _ => Now.AddDays(-8));
        AddRange(6, 45, n => Now.AddHours(-100).AddMinutes(n));

        var result = await FetchAsync(Account());

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(6, 40).Select(ExternalId).ToList());
        result.BacklogWalked.ShouldBeTrue();
        result.SkippedFirstRun.ShouldBe(0);
        result.LastError.ShouldBeNull();
        _server.ListRequests.Count.ShouldBe(2);
        var first = _server.ListRequests[0].Query;
        first["types[]"].ShouldBe("mention");
        first["limit"].ShouldBe(PageSize.ToString(CultureInfo.InvariantCulture));
        first.ShouldNotContainKey("min_id");
        first.ShouldNotContainKey("max_id");
        _server.ListRequests[1].Query["max_id"].ShouldBe(Id(6));
        result.Cursors.Single().LastTs.ShouldBe(Id(45));
    }

    [Test]
    public async Task A_first_read_keeps_only_the_newest_50_and_counts_the_rest_as_skipped_first_run()
    {
        AddRange(1, 70, n => Now.AddHours(-100).AddMinutes(n));

        var result = await FetchAsync(Account());

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(21, PassCap).Select(ExternalId).ToList());
        result.SkippedFirstRun.ShouldBe(20);
        result.BacklogWalked.ShouldBeTrue();
        result.Cursors.Single().LastTs.ShouldBe(Id(70));
        result.Messages.ShouldAllBe(message => message.IsChatBacklog);
    }

    [Test]
    public async Task A_first_read_stops_after_three_pages()
    {
        AddRange(1, 200, n => Now.AddHours(-100).AddMinutes(n));

        var result = await FetchAsync(Account());

        _server.ListRequests.Count.ShouldBe(MastodonDefaults.MaxPagesPerPass);
        result.BacklogWalked.ShouldBeFalse();
        result.Messages.Count.ShouldBe(PassCap);
        result.SkippedFirstRun.ShouldBe(MastodonDefaults.MaxPagesPerPass * PageSize - PassCap);
        result.Cursors.Single().LastTs.ShouldBe(Id(200));
    }

    [Test]
    public async Task An_empty_first_read_stores_a_cursor_row_without_an_id()
    {
        var result = await FetchAsync(Account());

        result.Messages.ShouldBeEmpty();
        var cursor = result.Cursors.Single();
        cursor.CursorKind.ShouldBe(ChatCursorKind.NotificationList);
        cursor.LastTs.ShouldBeNull();
        cursor.LastPolledUtc.ShouldBe(Now);
        cursor.ConversationId.ShouldBeEmpty();
        cursor.ThreadTs.ShouldBeEmpty();
        result.BacklogWalked.ShouldBeTrue();
        _server.ListRequests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_later_read_asks_with_min_id_of_the_stored_cursor()
    {
        AddRange(11, 13, n => Now.AddHours(-n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Count.ShouldBe(3);
        var request = _server.ListRequests.Single().Query;
        request["min_id"].ShouldBe(Id(10));
        request.ShouldNotContainKey("max_id");
        request["types[]"].ShouldBe("mention");
    }

    [Test]
    public async Task A_page_in_descending_order_is_sorted_ascending()
    {
        AddRange(11, 15, n => Now.AddHours(-1).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, 5).Select(ExternalId).ToList());
        result.Cursors.Single().LastTs.ShouldBe(Id(15));
    }

    [Test]
    public async Task More_than_fifty_new_mentions_return_the_oldest_fifty_and_the_cursor_stops_at_the_fiftieth()
    {
        AddRange(11, 70, n => Now.AddHours(-1).AddSeconds(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, PassCap).Select(ExternalId).ToList());
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PassCap));
        result.SkippedFirstRun.ShouldBe(0);
    }

    [Test]
    public async Task A_full_page_is_followed_by_one_more_request_with_min_id_of_its_newest_id()
    {
        AddRange(11, 10 + PageSize + 5, n => Now.AddHours(-1).AddSeconds(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        _server.ListRequests.Count.ShouldBe(2);
        _server.ListRequests[1].Query["min_id"].ShouldBe(Id(10 + PageSize));
        result.Messages.Count.ShouldBe(PageSize + 5);
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PageSize + 5));
    }

    [Test]
    public async Task A_read_that_finds_nothing_keeps_the_cursor_id_and_moves_the_poll_time()
    {
        var stored = Cursor(Id(10));

        var result = await FetchAsync(Account(), [stored]);

        result.Messages.ShouldBeEmpty();
        var cursor = result.Cursors.Single();
        cursor.Id.ShouldBe(stored.Id);
        cursor.LastTs.ShouldBe(Id(10));
        cursor.LastActivityUtc.ShouldBe(stored.LastActivityUtc);
        cursor.LastPolledUtc.ShouldBe(Now);
        stored.LastPolledUtc.ShouldBe(Now.AddMinutes(-5));
    }

    [Test]
    public async Task A_stored_external_id_is_not_returned_again()
    {
        AddRange(11, 13, n => Now.AddHours(-1).AddSeconds(n));
        var known = new HashSet<string>([ExternalId(12)], StringComparer.Ordinal);

        var result = await FetchAsync(Account(), [Cursor(Id(10))], known: known);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(11), ExternalId(13)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(13));
    }

    [Test]
    public async Task The_other_stored_cursors_travel_unchanged_with_the_new_set()
    {
        var other = new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.DialogList, ConversationId = string.Empty,
            ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = "5",
        };

        var result = await FetchAsync(Account(), [other, Cursor(Id(10))]);

        result.Cursors.Count.ShouldBe(2);
        result.Cursors.ShouldContain(other);
    }

    [Test]
    public async Task A_mention_a_reply_and_a_direct_message_get_their_chat_contexts()
    {
        _server.Add(
            Note(11, created: Now.AddHours(-3)),
            Note(12, created: Now.AddHours(-2), replyTo: OwnId),
            Note(13, created: Now.AddHours(-1), visibility: "direct", replyTo: OwnId));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ChatContext).ShouldBe([ChatContext.Mention, ChatContext.Reply, ChatContext.DirectMessage]);
        result.Messages.Select(message => message.Subject).ShouldBe([Host, Host, string.Empty]);
        var first = result.Messages[0];
        first.Platform.ShouldBe(MessagePlatform.Mastodon);
        first.Uid.ShouldBe(0);
        first.ExternalId.ShouldBe(ExternalId(11));
        first.SenderName.ShouldBe("Bob");
        first.SenderAddress.ShouldBe("bob@remote.example");
        first.Context.ShouldBeNull();
        first.ThreadTs.ShouldBeNull();
        first.ReceivedUtc.ShouldBe(Now.AddHours(-3));
        first.ReceivedUtc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Test]
    public async Task In_distill_mode_the_text_is_returned_and_in_notify_only_only_the_preview()
    {
        var longText = "<p>" + new string('x', 1000) + "</p>";
        _server.Add(Note(11, content: longText, created: Now.AddHours(-1)));

        var distilled = await FetchAsync(Account(SourceProcessingMode.Distill), [Cursor(Id(10))]);
        var previewed = await FetchAsync(Account(SourceProcessingMode.NotifyOnly, previewEnabled: true), [Cursor(Id(10))]);

        distilled.Messages.Single().BodyText.Length.ShouldBeGreaterThan(FieldLimits.NotifyPreviewMaxLength);
        var preview = previewed.Messages.Single().BodyText;
        preview.ShouldNotBeEmpty();
        preview.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
    }

    [Test]
    public async Task In_notify_only_without_preview_the_body_is_empty()
    {
        _server.Add(Note(11, content: "<p>" + TextMarker + "</p>", created: Now.AddHours(-1)));

        var result = await FetchAsync(Account(SourceProcessingMode.NotifyOnly, previewEnabled: false), [Cursor(Id(10))]);

        var message = result.Messages.Single();
        message.BodyText.ShouldBeEmpty();
        message.ContentLabel.ShouldBeNull();
        result.Messages.Select(candidate => candidate.BodyText + candidate.Subject + candidate.SenderName).ShouldAllBe(text => !text.Contains(TextMarker));
    }

    [Test]
    public async Task A_message_before_the_boundary_is_marked_backlog()
    {
        var account = Account(boundary: Now.AddMinutes(-30));
        _server.Add(Note(11, created: Now.AddMinutes(-60)), Note(12, created: Now.AddMinutes(-10)));

        var result = await FetchAsync(account, [Cursor(Id(10))]);

        result.Messages.Select(message => message.IsChatBacklog).ShouldBe([true, false]);
    }

    [Test]
    public async Task A_content_warning_message_carries_only_the_warning_line()
    {
        _server.Add(Note(11, content: "<p>" + TextMarker + "</p>", spoiler: "Politics", created: Now.AddHours(-1)));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Single().BodyText.ShouldBe("Politics");
    }

    [Test]
    public async Task A_bot_sender_is_marked_and_the_pass_rule_decides_what_follows()
    {
        _server.Add(Note(11, bot: true, created: Now.AddHours(-2)), Note(12, created: Now.AddHours(-1)));
        var account = Account();
        account.IncludeBotMessages = false;

        var result = await FetchAsync(account, [Cursor(Id(10))]);

        result.Messages.Select(message => message.IsFromBot).ShouldBe([true, false]);
    }

    [Test]
    public async Task A_page_of_only_noise_still_advances_the_cursor()
    {
        _server.HonoursTypes = false;
        _server.Add(Note(11, "favourite"), Note(12, "follow"), Note(13, "reblog"));
        var stored = Cursor(Id(10));

        var result = await FetchAsync(Account(), [stored]);

        result.Messages.ShouldBeEmpty();
        var cursor = result.Cursors.Single();
        cursor.LastTs.ShouldBe(Id(13));
        cursor.LastActivityUtc.ShouldBe(stored.LastActivityUtc);
        _server.ListRequests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_pass_that_ended_normally_advances_to_the_newest_id_seen_noise_included()
    {
        _server.HonoursTypes = false;
        _server.Add(Note(11, created: Now.AddHours(-1)), Note(12, "favourite"), Note(13, "follow"));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(11)]);
        var cursor = result.Cursors.Single();
        cursor.LastTs.ShouldBe(Id(13));
        cursor.LastActivityUtc.ShouldBe(Now.AddHours(-1));
    }

    [Test]
    public async Task A_page_of_noise_longer_than_a_page_is_walked_through_by_ids()
    {
        _server.HonoursTypes = false;
        AddRange(11, 10 + PageSize + 3, n => Now.AddHours(-1), type: "favourite");

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        _server.ListRequests.Count.ShouldBe(2);
        _server.ListRequests[1].Query["min_id"].ShouldBe(Id(10 + PageSize));
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PageSize + 3));
    }

    [Test]
    public async Task When_the_cap_ends_the_pass_the_cursor_stops_at_the_last_returned_message_not_at_the_noise_seen_after_it()
    {
        _server.HonoursTypes = false;
        AddRange(11, 65, n => Now.AddHours(-1).AddSeconds(n));
        AddRange(66, 70, n => Now.AddHours(-1), type: "favourite");

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Count.ShouldBe(PassCap);
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PassCap));
    }

    [Test]
    public async Task When_a_limit_ends_the_pass_the_cursor_stops_at_the_newest_message_handled_not_at_the_noise_seen_after_it()
    {
        _server.HonoursTypes = false;
        _server.Add(Note(11, created: Now.AddHours(-1)), Note(12, "favourite"));
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.Json(
            "[" + Note(12, "favourite").ToJsonString() + "," + Note(11, created: Now.AddHours(-1)).ToJsonString() + "]",
            new Dictionary<string, string> { [FakeMastodonServer.RemainingHeader] = "0" }));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(11)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(11));
        result.LastError.ShouldBe(SourceAccountErrors.MastodonRateLimited);
    }

    [Test]
    public async Task When_a_failure_ends_the_pass_after_a_good_page_the_cursor_stops_at_the_newest_message_handled()
    {
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.Json(
            "[" + string.Join(",", Enumerable.Range(11, PageSize).Select(n => Note(n, n == 10 + PageSize ? "favourite" : "mention", Now.AddHours(-1).AddSeconds(n)).ToJsonString())) + "]"));
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.TooManyRequests));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Count.ShouldBe(PageSize - 1);
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PageSize - 1));
        result.LastError.ShouldBe(SourceAccountErrors.MastodonRateLimited);
    }

    [Test]
    public async Task A_401_returns_sign_in_required_and_no_cursor_change()
    {
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Unauthorized));
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(Account(), cursors);

        result.SignInRequired.ShouldBeTrue();
        result.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
    }

    [Test]
    public async Task A_403_returns_unavailable_never_missing_scope()
    {
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(
            HttpStatusCode.Forbidden, new Dictionary<string, string> { ["WWW-Authenticate"] = "Bearer error=\"insufficient_scope\"" }));
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(Account(), cursors);

        result.SignInRequired.ShouldBeFalse();
        result.LastError.ShouldBe(SourceAccountErrors.MastodonUnavailable);
        result.Cursors.ShouldBe(cursors);
    }

    [Test]
    public async Task A_429_after_a_good_page_returns_the_good_page_with_the_rate_limited_error()
    {
        AddRange(11, 10 + PageSize, n => Now.AddHours(-1).AddSeconds(n));
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.Json(
            "[" + string.Join(",", Enumerable.Range(11, PageSize).Reverse().Select(n => Note(n, "mention", Now.AddHours(-1).AddSeconds(n)).ToJsonString())) + "]"));
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.TooManyRequests));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Count.ShouldBe(PageSize);
        result.LastError.ShouldBe(SourceAccountErrors.MastodonRateLimited);
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PageSize));
        _server.ListRequests.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_200_with_remaining_zero_uses_the_page_makes_no_further_request_and_reports_rate_limited()
    {
        AddRange(11, 10 + PageSize + 10, n => Now.AddHours(-1).AddSeconds(n));
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.Json(
            "[" + string.Join(",", Enumerable.Range(11, PageSize).Reverse().Select(n => Note(n, "mention", Now.AddHours(-1).AddSeconds(n)).ToJsonString())) + "]",
            new Dictionary<string, string> { [FakeMastodonServer.RemainingHeader] = "0" }));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Count.ShouldBe(PageSize);
        result.LastError.ShouldBe(SourceAccountErrors.MastodonRateLimited);
        _server.ListRequests.Count.ShouldBe(1);
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PageSize));
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.BadGateway)]
    [TestCase(HttpStatusCode.Redirect)]
    public async Task A_failure_on_the_first_request_returns_unavailable_and_the_old_cursors(HttpStatusCode status)
    {
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(status));
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(Account(), cursors);

        result.LastError.ShouldBe(SourceAccountErrors.MastodonUnavailable);
        result.SignInRequired.ShouldBeFalse();
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
        result.Cursors[0].LastPolledUtc.ShouldBe(Now.AddMinutes(-5));
    }

    [Test]
    public async Task A_notification_dated_in_the_future_is_taken_with_the_time_of_the_pass_in_a_later_read()
    {
        AddRange(11, 12, n => Now.AddHours(-1).AddSeconds(n));
        _server.Add(Note(13, created: Now.AddYears(500)));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Count.ShouldBe(3);
        result.Messages.ShouldAllBe(message => message.ReceivedUtc <= Now);
        result.Messages.Single(message => message.ExternalId == ExternalId(13)).ReceivedUtc.ShouldBe(Now);
        result.Cursors.Single().LastTs.ShouldBe(Id(13));
        result.Cursors.Single().LastActivityUtc.ShouldBe(Now);
    }

    [Test]
    public async Task A_notification_dated_in_the_future_is_taken_with_the_time_of_the_pass_in_a_first_read()
    {
        AddRange(1, 2, n => Now.AddHours(-1).AddSeconds(n));
        _server.Add(Note(3, created: Now.AddYears(500)));

        var result = await FetchAsync(Account());

        result.Messages.ShouldAllBe(message => message.ReceivedUtc <= Now);
        result.Messages.Single(message => message.ExternalId == ExternalId(3)).ReceivedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task A_page_that_only_holds_older_ids_than_the_stored_cursor_does_not_move_the_cursor_back()
    {
        _server.Handler.On(ListPath, _ => FakeMastodonAnswer.Json("[" + Note(5, created: Now.AddHours(-3)).ToJsonString() + "]"));
        var stored = Cursor(Id(10));

        var result = await FetchAsync(Account(), [stored]);

        result.Cursors.Single().LastTs.ShouldBe(Id(10));
        result.Cursors.Single().LastActivityUtc.ShouldBe(stored.LastActivityUtc);
    }

    [Test]
    public async Task An_absurdly_high_id_is_accepted_once_and_the_cursor_never_comes_back_from_it()
    {
        const string Huge = "999999999999999999999999";
        var huge = MastodonTestJson.Notification(Huge, created: Iso(Now.AddHours(-1)));
        _server.Handler.On(ListPath, _ => FakeMastodonAnswer.Json("[" + huge + "]"));

        var first = await FetchAsync(Account(), [Cursor(Id(10))]);
        _server.Handler.On(ListPath, _ => FakeMastodonAnswer.Json("[" + Note(11).ToJsonString() + "]"));
        var second = await FetchAsync(Account(), first.Cursors);

        first.Cursors.Single().LastTs.ShouldBe(Huge);
        second.Cursors.Single().LastTs.ShouldBe(Huge);
    }

    [Test]
    public async Task A_later_page_that_is_always_too_large_is_asked_with_40_then_10_then_1_and_the_cursor_stays()
    {
        AddRange(11, 10 + PageSize, n => Now.AddHours(-1).AddSeconds(n));
        ServeTooLargeAbove(0);
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(Account(), cursors);

        AskedLimits().ShouldBe([PageSize, MastodonDefaults.ReducedPageLimit, MastodonDefaults.SingleItemPageLimit]);
        _server.ListRequests.ShouldAllBe(request => request.Query["min_id"] == Id(10));
        result.LastError.ShouldBe(SourceAccountErrors.MastodonItemTooLarge);
        result.Messages.ShouldBeEmpty();
        result.SignInRequired.ShouldBeFalse();
        result.Cursors.ShouldBe(cursors);
        LogShowsNoContent();
    }

    [Test]
    public async Task A_later_page_that_is_too_large_at_40_is_read_with_10_and_moves_the_cursor_over_those_10()
    {
        AddRange(11, 10 + PageSize, n => Now.AddHours(-1).AddSeconds(n));
        ServeTooLargeAbove(MastodonDefaults.ReducedPageLimit);

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        AskedLimits().ShouldBe([PageSize, MastodonDefaults.ReducedPageLimit]);
        result.LastError.ShouldBeNull();
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, MastodonDefaults.ReducedPageLimit).Select(ExternalId).ToList());
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + MastodonDefaults.ReducedPageLimit));
    }

    [Test]
    public async Task A_later_page_that_is_too_large_at_40_and_10_is_read_one_notification_at_a_time()
    {
        AddRange(11, 10 + PageSize, n => Now.AddHours(-1).AddSeconds(n));
        ServeTooLargeAbove(MastodonDefaults.SingleItemPageLimit);

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        AskedLimits().ShouldBe([PageSize, MastodonDefaults.ReducedPageLimit, MastodonDefaults.SingleItemPageLimit]);
        result.LastError.ShouldBeNull();
        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(11)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(11));
    }

    [Test]
    public async Task A_first_read_that_is_always_too_large_writes_the_distinct_error_and_keeps_the_old_cursors()
    {
        AddRange(1, 5, n => Now.AddHours(-1).AddSeconds(n));
        ServeTooLargeAbove(0);

        var result = await FetchAsync(Account());

        AskedLimits().ShouldBe([PageSize, MastodonDefaults.ReducedPageLimit, MastodonDefaults.SingleItemPageLimit]);
        result.LastError.ShouldBe(SourceAccountErrors.MastodonItemTooLarge);
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBeEmpty();
    }

    [Test]
    public async Task A_too_large_second_page_keeps_the_first_page_and_the_cursor_stops_after_it()
    {
        AddRange(11, 10 + PageSize + 5, n => Now.AddHours(-1).AddSeconds(n));
        var secondPageMinId = Id(10 + PageSize);
        _server.Handler.On(ListPath, request => request.Query.TryGetValue("min_id", out var minId) && minId == secondPageMinId
            ? TooLargeAnswer()
            : _server.Answer(request));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Count.ShouldBe(PageSize);
        result.LastError.ShouldBe(SourceAccountErrors.MastodonItemTooLarge);
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PageSize));
    }

    [Test]
    public async Task A_cancellation_keeps_what_was_read_and_reports_the_time_limit()
    {
        using var cancellation = new CancellationTokenSource();
        AddRange(11, 10 + PageSize, n => Now.AddHours(-1).AddSeconds(n));
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.Json(
            "[" + string.Join(",", Enumerable.Range(11, PageSize).Reverse().Select(n => Note(n, "mention", Now.AddHours(-1).AddSeconds(n)).ToJsonString())) + "]"));
        _server.Handler.On(ListPath, _ =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        var result = await FetchAsync(Account(), [Cursor(Id(10))], cancellation.Token);

        result.Messages.Count.ShouldBe(PageSize);
        result.LastError.ShouldBe(SourceAccountErrors.MastodonTimeLimit);
        result.SignInRequired.ShouldBeFalse();
        result.Cursors.Single().LastTs.ShouldBe(Id(10 + PageSize));
    }

    [Test]
    public async Task A_first_read_hit_by_the_time_limit_writes_no_cursor_and_the_next_pass_is_again_a_first_read()
    {
        using var cancellation = new CancellationTokenSource();
        AddRange(1, PageSize + 5, n => Now.AddHours(-1).AddSeconds(n));
        _server.Handler.On(ListPath, request =>
        {
            if (request.Query.ContainsKey("max_id"))
            {
                cancellation.Cancel();
                throw new OperationCanceledException(cancellation.Token);
            }

            return _server.Answer(request);
        });

        var first = await FetchAsync(Account(), cancellationToken: cancellation.Token);

        first.Messages.Count.ShouldBe(PageSize);
        first.LastError.ShouldBe(SourceAccountErrors.MastodonTimeLimit);
        first.Cursors.ShouldBeEmpty();

        _server.Handler.On(ListPath, _server.Answer);
        var known = first.Messages.Select(message => message.ExternalId).ToHashSet(StringComparer.Ordinal);
        var second = await FetchAsync(Account(), first.Cursors, known: known);

        second.Messages.Count.ShouldBe(5);
        second.LastError.ShouldBeNull();
        second.Cursors.Single().LastTs.ShouldBe(Id(PageSize + 5));
    }

    [Test]
    public async Task A_cancellation_before_anything_was_read_returns_the_old_cursors_and_the_time_limit()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(Account(), cursors, cancellation.Token);

        result.Messages.ShouldBeEmpty();
        result.LastError.ShouldBe(SourceAccountErrors.MastodonTimeLimit);
        result.Cursors.ShouldBe(cursors);
        _server.Handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task No_request_other_than_the_list_is_made_by_a_read()
    {
        AddRange(11, 13, n => Now.AddHours(-1).AddSeconds(n));

        await FetchAsync(Account(), [Cursor(Id(10))]);
        await FetchAsync(Account());

        _server.Handler.Requests.ShouldAllBe(request => request.Path == ListPath && request.HttpMethod == HttpMethod.Get);
        _server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task Every_request_goes_to_the_stored_host_with_the_token_in_the_header_only()
    {
        AddRange(11, 13, n => Now.AddHours(-1).AddSeconds(n));

        await FetchAsync(Account(), [Cursor(Id(10))]);
        await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        _server.Handler.Requests.Count.ShouldBe(2);
        _server.Handler.Requests.ShouldAllBe(request => request.Uri.Host == Host && request.Uri.Scheme == Uri.UriSchemeHttps);
        _server.Handler.Requests.ShouldAllBe(request => request.AuthorizationParameter == Token && !request.Uri.Query.Contains(Token));
    }

    [TestCase("localhost")]
    [TestCase("Social.Example")]
    [TestCase("evil.example/x")]
    [TestCase("social.example:8443")]
    [TestCase("10.0.0.1")]
    [TestCase("")]
    public async Task A_stored_host_that_is_not_a_normalised_host_makes_no_request(string host)
    {
        var account = Account();
        account.Host = host;
        var cursors = new[] { Cursor(Id(10)) };

        var result = await FetchAsync(account, cursors);
        var stored = await _reader.FetchStoredAsync(account, MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        result.LastError.ShouldBe(SourceAccountErrors.MastodonUnavailable);
        result.Cursors.ShouldBe(cursors);
        stored.Status.ShouldBe(ChatStoredStatus.Failed);
        _server.Handler.Requests.ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("abc")]
    [TestCase("0109")]
    public async Task An_account_without_a_valid_own_account_id_makes_no_request(string? ownId)
    {
        var account = Account();
        account.ExternalUserId = ownId;

        var result = await FetchAsync(account, [Cursor(Id(10))]);

        result.LastError.ShouldBe(SourceAccountErrors.MastodonUnavailable);
        _server.Handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_stored_cursor_with_an_invalid_id_is_read_like_a_first_read()
    {
        var result = await FetchAsync(Account(), [Cursor("not-an-id")]);

        _server.ListRequests.Single().Query.ShouldNotContainKey("min_id");
        result.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_failing_read_logs_no_token_host_id_or_text()
    {
        _server.Add(Note(11, content: "<p>" + TextMarker + "</p>", created: Now.AddHours(-1)));
        _server.Handler.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.InternalServerError));

        await FetchAsync(Account(), [Cursor(Id(10))]);
        await FetchAsync(Account(), [Cursor(Id(10))]);

        _logs.AllText.ShouldAllBe(line => !line.Contains(Token) && !line.Contains(Host) && !line.Contains(TextMarker) && !line.Contains(Id(11)));
    }

    [Test]
    public async Task A_waiting_message_is_read_again_by_its_notification_id()
    {
        _server.Add(Note(11, content: "<p>" + TextMarker + "</p>", created: Now.AddHours(-1), replyTo: OwnId));
        var stored = StoredRef(ExternalId(11));
        stored.ChatContext = ChatContext.Reply;

        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), stored, NoIds, CancellationToken.None);

        result.Status.ShouldBe(ChatStoredStatus.Found);
        var message = result.Message!;
        message.ExternalId.ShouldBe(ExternalId(11));
        message.Subject.ShouldBe(stored.Subject);
        message.BodyText.ShouldBe(TextMarker);
        message.Platform.ShouldBe(MessagePlatform.Mastodon);
        _server.Handler.Requests.Single().Path.ShouldBe(FakeMastodonServer.OnePathPrefix + Id(11));
    }

    [Test]
    public async Task A_404_is_gone()
    {
        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        result.Status.ShouldBe(ChatStoredStatus.Gone);
    }

    [Test]
    public async Task A_notification_that_is_no_longer_a_mention_is_gone()
    {
        _server.Add(Note(11, "favourite"));

        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        result.Status.ShouldBe(ChatStoredStatus.Gone);
    }

    [Test]
    public async Task An_answer_for_another_notification_than_the_requested_one_is_gone()
    {
        _server.Handler.OnJson(FakeMastodonServer.OnePathPrefix + Id(11), Note(12, created: Now.AddHours(-1)).ToJsonString());

        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        result.Status.ShouldBe(ChatStoredStatus.Gone);
        result.Message.ShouldBeNull();
    }

    [Test]
    public async Task A_401_on_the_re_read_is_sign_in_required()
    {
        _server.Handler.Enqueue(FakeMastodonServer.OnePathPrefix + Id(11), FakeMastodonAnswer.WithStatus(HttpStatusCode.Unauthorized));

        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        result.Status.ShouldBe(ChatStoredStatus.SignInRequired);
    }

    [Test]
    public async Task A_429_on_the_re_read_is_unavailable()
    {
        _server.Handler.Enqueue(FakeMastodonServer.OnePathPrefix + Id(11), FakeMastodonAnswer.WithStatus(HttpStatusCode.TooManyRequests));

        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        result.Status.ShouldBe(ChatStoredStatus.Unavailable);
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.Forbidden)]
    public async Task Another_failure_on_the_re_read_is_failed(HttpStatusCode status)
    {
        _server.Handler.Enqueue(FakeMastodonServer.OnePathPrefix + Id(11), FakeMastodonAnswer.WithStatus(status));

        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        result.Status.ShouldBe(ChatStoredStatus.Failed);
    }

    [TestCase("")]
    [TestCase("not-an-id")]
    [TestCase("10011")]
    [TestCase("10011:")]
    [TestCase("10011:50011:9")]
    public async Task A_malformed_external_id_is_failed_without_a_request(string externalId)
    {
        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(externalId), NoIds, CancellationToken.None);

        result.Status.ShouldBe(ChatStoredStatus.Failed);
        _server.Handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_re_read_never_returns_context_lines()
    {
        _server.Add(Note(11, created: Now.AddHours(-1)));

        var result = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        result.Message!.Context.ShouldBeNull();
        result.Message.ThreadTs.ShouldBeNull();
    }

    [Test]
    public async Task A_reference_excluded_from_ai_or_an_account_without_ai_gets_no_full_text_on_the_re_read()
    {
        var longText = "<p>" + new string('x', 1000) + "</p>";
        _server.Add(Note(11, content: longText, created: Now.AddHours(-1)));
        var excluded = StoredRef(ExternalId(11));
        excluded.ExcludedFromAi = true;

        var fromExcluded = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), excluded, NoIds, CancellationToken.None);
        var fromNotifyOnly = await _reader.FetchStoredAsync(
            Account(SourceProcessingMode.NotifyOnly), MailboxCredential.AccessToken(Token), StoredRef(ExternalId(11)), NoIds, CancellationToken.None);

        fromExcluded.Message!.BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        fromNotifyOnly.Message!.BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
    }

    private static FakeMastodonAnswer TooLargeAnswer() => FakeMastodonAnswer.Json("[" + new string(' ', TwoMegabytes + 1) + "]");

    private void ServeTooLargeAbove(int largestOkLimit) =>
        _server.Handler.On(ListPath, request =>
            int.Parse(request.Query["limit"], CultureInfo.InvariantCulture) > largestOkLimit ? TooLargeAnswer() : _server.Answer(request));

    private List<int> AskedLimits() =>
        _server.ListRequests.Select(request => int.Parse(request.Query["limit"], CultureInfo.InvariantCulture)).ToList();

    private void LogShowsNoContent()
    {
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(TextMarker);
    }

    private static string Id(int number) => (IdBase + number).ToString(CultureInfo.InvariantCulture);

    private static string ExternalId(int number) => MastodonId.BuildExternalId(Id(number), (StatusBase + number).ToString(CultureInfo.InvariantCulture));

    private static string Iso(DateTime utc) => utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static JsonObject Note(
        int number, string type = "mention", DateTime? created = null, string visibility = "public", string? replyTo = null,
        string content = "<p>Hello</p>", string spoiler = "", bool bot = false) =>
        MastodonTestJson.NotificationNode(
            Id(number), type, (StatusBase + number).ToString(CultureInfo.InvariantCulture), content: content, visibility: visibility,
            inReplyToAccountId: replyTo, spoilerText: spoiler, bot: bot, created: Iso(created ?? Now.AddHours(-1).AddSeconds(number)));

    private void AddRange(int from, int to, Func<int, DateTime> created, string type = "mention")
    {
        for (var number = from; number <= to; number++)
        {
            _server.Add(Note(number, type, created(number)));
        }
    }

    private static SourceAccount Account(
        SourceProcessingMode mode = SourceProcessingMode.Distill, bool previewEnabled = true, DateTime? boundary = null) => new()
    {
        Id = AccountId, Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, Host = Host, UseSsl = true, Port = MastodonDefaults.HttpsPort,
        ExternalUserId = OwnId, UserName = "owner@social.example", ProcessingMode = mode, NotifyPreviewEnabled = previewEnabled,
        ChatBacklogBoundaryUtc = boundary, CreatedUtc = Now, IncludeBotMessages = true, ProtectedSecret = "protected",
    };

    private static ChatCursor Cursor(string lastId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.NotificationList, ConversationId = string.Empty,
        ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = lastId, LastActivityUtc = Now.AddDays(-1), LastPolledUtc = Now.AddMinutes(-5),
    };

    private static MessageRef StoredRef(string externalId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, ExternalId = externalId, Platform = MessagePlatform.Mastodon,
        Subject = Host, ChatContext = ChatContext.Mention, ReceivedUtc = Now.AddHours(-1),
    };

    private Task<ChatFetchResult> FetchAsync(
        SourceAccount account, IReadOnlyList<ChatCursor>? cursors = null, CancellationToken cancellationToken = default, IReadOnlySet<string>? known = null) =>
        _reader.FetchNewAsync(
            account, MailboxCredential.AccessToken(Token), SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode),
            cursors ?? [], known ?? NoIds, NoIds, cancellationToken);

    private MastodonChatReader CreateReader(FakeMastodonServer server)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var http = new HttpClient(server.Handler, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, MastodonApiConstants.ClientOptions);
            return http;
        });
        var client = new MastodonApiClient(factory, MastodonApiConstants.ClientOptions, new CapturingLogger<MastodonApiClient>(_logs));
        return new MastodonChatReader(client, new FixedClock(Now), new CapturingLogger<MastodonChatReader>(_logs));
    }
}
