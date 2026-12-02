// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Hacker News reader against the fake API: the watch set of own items, the first read (newest replies, budget, walked), later
/// reads (ascending above the watermark, contiguous cursor, known ids, cap), classification, modes, errors and the re-read of one
/// stored reply. Every failing path also checks the log for content.
/// </summary>
[TestFixture]
public class HackerNewsChatReaderTests
{
    private const string Owner = "owner";
    private const string Other = "anna";
    private const string Title = "Show HN: my-title-marker";
    private const string TextMarker = "reply-text-marker-3f9a";
    private const long Story = 1001;
    private const int ReplyBase = 5000;
    private const int PassCap = HackerNewsDefaults.MaxNewMessagesPerPass;

    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly IReadOnlySet<string> NoIds = new HashSet<string>(StringComparer.Ordinal);

    private FakeHackerNewsHttpHandler _api = null!;
    private LogCapture _logs = null!;
    private HackerNewsChatReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _api = new FakeHackerNewsHttpHandler();
        _logs = new LogCapture();
        _reader = CreateReader();
    }

    [TearDown]
    public void TearDown() => _api.Dispose();

    [Test]
    public async Task A_first_read_takes_the_newest_replies_of_the_watched_items_and_reports_the_backlog_walked()
    {
        OwnStory(Story, Now.AddDays(-2), Range(1, 5));
        Replies(1, 5, n => Now.AddDays(-1).AddMinutes(n));
        User(Story);

        var result = await FetchAsync(Account());

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(1, 5).Select(ExternalId).ToList());
        result.Messages.ShouldAllBe(message => message.Subject == Title && message.Platform == MessagePlatform.HackerNews);
        result.BacklogWalked.ShouldBeTrue();
        result.SkippedFirstRun.ShouldBe(0);
        result.LastError.ShouldBeNull();
        result.SignInRequired.ShouldBeFalse();
        result.Cursors.Single().LastTs.ShouldBe(Id(5));
        result.Cursors.Single().CursorKind.ShouldBe(ChatCursorKind.NotificationList);
    }

    [Test]
    public async Task A_first_read_keeps_at_most_50_and_counts_the_rest_as_skipped()
    {
        OwnStory(Story, Now.AddDays(-2), Range(1, 55));
        Replies(1, 55, n => Now.AddDays(-1).AddMinutes(n));
        User(Story);

        var result = await FetchAsync(Account());

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(6, PassCap).Select(ExternalId).ToList());
        result.SkippedFirstRun.ShouldBe(5);
        result.BacklogWalked.ShouldBeTrue();
        result.Cursors.Single().LastTs.ShouldBe(Id(55));
    }

    [Test]
    public async Task A_first_read_stops_at_the_reply_fetch_budget_and_does_not_report_walked()
    {
        OwnStory(Story, Now.AddDays(-2), Range(1, 70));
        Replies(1, 70, n => Now.AddDays(-1).AddMinutes(n));
        User(Story);

        var result = await FetchAsync(Account());

        _api.Requests.Count.ShouldBe(1 + 1 + HackerNewsDefaults.MaxReplyFetchesPerPass);
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(21, PassCap).Select(ExternalId).ToList());
        result.SkippedFirstRun.ShouldBe(10);
        result.BacklogWalked.ShouldBeFalse();
        result.Cursors.Single().LastTs.ShouldBe(Id(70));
    }

    [Test]
    public async Task A_first_read_without_any_reply_stores_the_highest_submitted_id()
    {
        OwnStory(Story, Now.AddDays(-1));
        OwnStory(900, Now.AddDays(-20));
        User(900, Story);

        var result = await FetchAsync(Account());

        result.Messages.ShouldBeEmpty();
        result.Cursors.Single().LastTs.ShouldBe(Story.ToString(CultureInfo.InvariantCulture));
        _api.Paths.ShouldBe([UserPath(), ItemPath(Story), ItemPath(900)]);
    }

    [Test]
    public async Task A_first_read_takes_its_cursor_only_from_items_it_fetched_never_from_a_gone_submitted_id()
    {
        const long absurd = 999_999_999_999_999_999;
        OwnStory(Story, Now.AddDays(-1));
        User(absurd, Story);

        var result = await FetchAsync(Account());

        _api.Paths.ShouldContain(ItemPath(absurd));
        result.Cursors.Single().LastTs.ShouldBe(Story.ToString(CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task A_first_read_hit_by_the_time_limit_writes_no_cursor_and_the_next_pass_is_again_a_first_read()
    {
        using var cancellation = new CancellationTokenSource();
        OwnStory(Story, Now.AddDays(-1), Range(1, 3));
        Replies(1, 3, n => Now.AddHours(-5).AddMinutes(n));
        User(Story);
        _api.BeforeAnswer = async (request, _) =>
        {
            if (request.Path == ItemPath(ReplyBase + 2))
            {
                await cancellation.CancelAsync();
                cancellation.Token.ThrowIfCancellationRequested();
            }
        };

        var first = await FetchAsync(Account(), cancellationToken: cancellation.Token);

        first.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(3)]);
        first.LastError.ShouldBe(SourceAccountErrors.HackerNewsTimeLimit);
        first.Cursors.ShouldBeEmpty();

        _api.BeforeAnswer = null;
        var second = await FetchAsync(Account(), first.Cursors, known: new HashSet<string>([ExternalId(3)], StringComparer.Ordinal));

        second.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(1), ExternalId(2)], ignoreOrder: true);
        second.LastError.ShouldBeNull();
        second.Cursors.Single().LastTs.ShouldBe(Id(3));
    }

    [Test]
    public async Task A_reply_dropped_for_its_author_name_is_counted_in_a_log_line_without_content()
    {
        const string badName = "bad name marker!";
        OwnStory(Story, Now.AddDays(-1), Range(1, 3));
        Replies(1, 3, n => Now.AddHours(-5).AddMinutes(n));
        _api.SetItem(Id(2), HackerNewsTestJson.Comment(ReplyBase + 2, badName, Story, Now.AddHours(-5), TextMarker));
        User(Story);

        var result = await FetchAsync(Account(), [Cursor(Id(0))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(1), ExternalId(3)]);
        var line = _logs.Entries.Single(entry => entry.Message.Contains("author name", StringComparison.Ordinal));
        line.Message.ShouldContain(AccountId.ToString());
        line.Message.ShouldContain(" 1 ");
        string.Join(" ", _logs.AllText).ShouldNotContain(badName);
        LogShowsNoContent();
    }

    [Test]
    public async Task A_first_read_of_a_user_without_any_item_writes_no_cursor()
    {
        User();

        var result = await FetchAsync(Account());

        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBeEmpty();
        result.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_first_read_stopped_by_a_failure_returns_the_selected_replies_and_writes_no_cursor()
    {
        OwnStory(Story, Now.AddDays(-2), Range(1, 5));
        Replies(1, 5, n => Now.AddDays(-1).AddMinutes(n));
        User(Story);
        _api.Answer(ItemPath(ReplyBase + 3), FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));

        var result = await FetchAsync(Account());

        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(4), ExternalId(5)]);
        result.Cursors.ShouldBeEmpty();
        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsUnavailable);
        result.BacklogWalked.ShouldBeFalse();
        LogShowsNoContent();
    }

    [Test]
    public async Task Only_own_items_younger_than_15_days_are_watched_and_the_walk_stops_at_the_first_older_one()
    {
        OwnStory(1003, Now.AddDays(-1), ReplyBase + 3);
        OwnStory(1002, Now.AddDays(-16), ReplyBase + 2);
        OwnStory(1001, Now.AddDays(-17), ReplyBase + 1);
        Reply(3, 1003, Now.AddHours(-1));
        Reply(2, 1002, Now.AddHours(-1));
        User(1001, 1002, 1003);

        var result = await FetchAsync(Account(), [Cursor("4000")]);

        _api.Paths.ShouldBe([UserPath(), ItemPath(1003), ItemPath(1002), ItemPath(ReplyBase + 3)]);
        result.Messages.Select(message => message.ExternalId).ShouldBe([HackerNewsId.BuildExternalId(Id(3), "1003")]);
    }

    [Test]
    public async Task At_most_30_own_items_are_watched()
    {
        var own = Enumerable.Range(1, 35).Select(n => 1000L + n).ToArray();
        foreach (var id in own)
        {
            OwnStory(id, Now.AddDays(-1));
        }

        User(own);

        await FetchAsync(Account(), [Cursor("4000")]);

        _api.Requests.Count.ShouldBe(1 + HackerNewsDefaults.MaxWatchedItems);
        _api.Paths.ShouldNotContain(ItemPath(1005));
    }

    [Test]
    public async Task A_deleted_job_or_foreign_own_item_is_skipped()
    {
        _api.SetItem("1004", HackerNewsTestJson.Item(1004, "story", Owner, Now.AddDays(-1), [ReplyBase + 4], title: "T", deleted: true));
        _api.SetItem("1003", HackerNewsTestJson.Item(1003, "job", Owner, Now.AddDays(-1), [ReplyBase + 3], title: "T"));
        _api.SetItem("1002", HackerNewsTestJson.Story(1002, "other", Now.AddDays(-1), "T", ReplyBase + 2));
        OwnStory(Story, Now.AddDays(-1), ReplyBase + 1);
        Reply(1, Story, Now.AddHours(-1));
        User(Story, 1002, 1003, 1004);

        var result = await FetchAsync(Account(), [Cursor("4000")]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(1)]);
        _api.Paths.Where(path => path.StartsWith("v0/item/5", StringComparison.Ordinal)).ShouldBe([ItemPath(ReplyBase + 1)]);
    }

    [Test]
    public async Task The_order_of_submitted_does_not_matter()
    {
        OwnStory(Story, Now.AddDays(-2), Range(1, 3));
        OwnStory(900, Now.AddDays(-20));
        Replies(1, 3, n => Now.AddDays(-1).AddMinutes(n));
        User(Story, 900);
        var descending = await FetchAsync(Account());
        User(900, Story);

        var ascending = await FetchAsync(Account());

        ascending.Messages.Select(message => message.ExternalId).ShouldBe(descending.Messages.Select(message => message.ExternalId));
        ascending.Cursors.Single().LastTs.ShouldBe(descending.Cursors.Single().LastTs);
    }

    [Test]
    public async Task A_failure_while_reading_own_items_reads_no_reply_and_keeps_the_cursor()
    {
        OwnStory(Story, Now.AddDays(-1), ReplyBase + 4001);
        User(Story);
        _api.Answer(ItemPath(Story), FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        var cursors = new[] { Cursor("4000") };

        var result = await FetchAsync(Account(), cursors);

        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsUnavailable);
        _api.Paths.ShouldBe([UserPath(), ItemPath(Story)]);
    }

    [Test]
    public async Task Only_kids_above_the_cursor_are_fetched_in_ascending_order()
    {
        OwnStory(Story, Now.AddDays(-1), ReplyBase + 4, ReplyBase + 2, ReplyBase + 3, ReplyBase + 1);
        Replies(1, 4, n => Now.AddHours(-5).AddMinutes(n));
        User(Story);

        var result = await FetchAsync(Account(), [Cursor(Id(2))]);

        _api.Paths.ShouldBe([UserPath(), ItemPath(Story), ItemPath(ReplyBase + 3), ItemPath(ReplyBase + 4)]);
        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(3), ExternalId(4)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(4));
        result.Cursors.Single().LastActivityUtc.ShouldBe(Now.AddHours(-5).AddMinutes(4));
    }

    [Test]
    public async Task A_known_external_id_is_skipped_without_a_request()
    {
        OwnStory(Story, Now.AddDays(-1), Range(3, 2));
        Replies(3, 4, n => Now.AddHours(-5).AddMinutes(n));
        User(Story);

        var result = await FetchAsync(Account(), [Cursor(Id(2))], known: new HashSet<string>([ExternalId(3)], StringComparer.Ordinal));

        _api.Paths.ShouldNotContain(ItemPath(ReplyBase + 3));
        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(4)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(4));
    }

    [Test]
    public async Task Noise_moves_the_cursor_once_and_is_never_fetched_again()
    {
        OwnStory(Story, Now.AddDays(-1), ReplyBase + 3);
        _api.SetItem(Id(3), HackerNewsTestJson.Comment(ReplyBase + 3, Owner, Story, Now.AddHours(-1), "mine"));
        User(Story);

        var first = await FetchAsync(Account(), [Cursor(Id(2))]);
        _api.ClearRequests();
        var second = await FetchAsync(Account(), first.Cursors);

        first.Messages.ShouldBeEmpty();
        first.Cursors.Single().LastTs.ShouldBe(Id(3));
        second.Messages.ShouldBeEmpty();
        _api.Paths.ShouldNotContain(ItemPath(ReplyBase + 3));
    }

    [Test]
    public async Task A_failure_in_the_middle_stops_the_cursor_before_the_failed_kid()
    {
        OwnStory(Story, Now.AddDays(-1), Range(3, 3));
        Replies(3, 5, n => Now.AddHours(-5).AddMinutes(n));
        User(Story);
        _api.Answer(ItemPath(ReplyBase + 4), FakeHttpAnswer.WithStatus(HttpStatusCode.Forbidden));

        var result = await FetchAsync(Account(), [Cursor(Id(2))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(3)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(3));
        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsUnavailable);
        _api.Paths.ShouldNotContain(ItemPath(ReplyBase + 5));
        LogShowsNoContent();
    }

    [Test]
    public async Task More_than_50_replies_take_two_passes_in_order()
    {
        OwnStory(Story, Now.AddDays(-1), Range(1, 55));
        Replies(1, 55, n => Now.AddHours(-5).AddMinutes(n));
        User(Story);

        var first = await FetchAsync(Account(), [Cursor(Id(0))]);
        var second = await FetchAsync(Account(), first.Cursors);

        first.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(1, PassCap).Select(ExternalId).ToList());
        first.Cursors.Single().LastTs.ShouldBe(Id(PassCap));
        second.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(51, 5).Select(ExternalId).ToList());
        second.Cursors.Single().LastTs.ShouldBe(Id(55));
    }

    [Test]
    public async Task At_most_92_requests_are_made_in_one_pass_when_31_items_are_read()
    {
        _api.SetItem("1100", HackerNewsTestJson.Item(1100, "story", Owner, Now.AddDays(-1), [], title: "T", deleted: true));
        var own = new List<long> { 1100 };
        var reply = 0;
        for (var item = 1001L; item <= 1030; item++)
        {
            var kids = Enumerable.Range(reply + 1, 3).Select(n => (long)(ReplyBase + n)).ToArray();
            OwnStory(item, Now.AddDays(-1), kids);
            foreach (var kid in kids)
            {
                _api.SetItem(kid.ToString(CultureInfo.InvariantCulture), HackerNewsTestJson.Comment(kid, Other, item, Now.AddHours(-1), "x"));
            }

            reply += 3;
            own.Add(item);
        }

        User([.. own]);

        await FetchAsync(Account());

        _api.Requests.Count.ShouldBe(1 + HackerNewsDefaults.MaxOwnItemFetches + HackerNewsDefaults.MaxReplyFetchesPerPass);
        _api.Requests.Count.ShouldBe(92);
    }

    [Test]
    public async Task At_most_31_own_item_requests_are_made_when_every_own_item_is_deleted()
    {
        var own = Enumerable.Range(1, 40).Select(n => 1000L + n).ToArray();
        foreach (var id in own)
        {
            _api.SetItem(id.ToString(CultureInfo.InvariantCulture), HackerNewsTestJson.Item(id, "story", Owner, Now.AddDays(-1), [], title: "T", deleted: true));
        }

        User(own);

        await FetchAsync(Account(), [Cursor("4000")]);

        _api.Requests.Count.ShouldBe(1 + HackerNewsDefaults.MaxOwnItemFetches);
    }

    [Test]
    public async Task A_new_own_item_after_the_cursor_is_watched_and_its_replies_are_read()
    {
        OwnStory(Story, Now.AddDays(-3), Range(1, 2));
        Replies(1, 2, n => Now.AddDays(-2).AddMinutes(n));
        OwnStory(1005, Now.AddHours(-2), ReplyBase + 6);
        Reply(6, 1005, Now.AddHours(-1));
        User(Story, 1005);

        var result = await FetchAsync(Account(), [Cursor(Id(2))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([HackerNewsId.BuildExternalId(Id(6), "1005")]);
        result.Cursors.Single().LastTs.ShouldBe(Id(6));
    }

    [Test]
    public async Task A_reply_to_a_story_carries_the_story_title_and_a_reply_to_a_comment_the_site_label()
    {
        OwnStory(Story, Now.AddDays(-1), ReplyBase + 1);
        _api.SetItem("1002", HackerNewsTestJson.Comment(1002, Owner, 999, Now.AddDays(-1), "my comment", [ReplyBase + 2]));
        Reply(1, Story, Now.AddHours(-2));
        Reply(2, 1002, Now.AddHours(-1));
        User(Story, 1002);

        var result = await FetchAsync(Account(), [Cursor("4000")]);

        result.Messages.Select(message => message.Subject).ShouldBe([Title, "Hacker News"]);
        result.Messages.ShouldAllBe(message => message.ChatContext == ChatContext.Reply && message.SenderName == Other && !message.IsFromBot);
    }

    [Test]
    public async Task Distill_mode_hands_out_text_notify_only_the_preview_or_nothing()
    {
        var longText = TextMarker + new string('x', 1000);
        OwnStory(Story, Now.AddDays(-1), ReplyBase + 1);
        _api.SetItem(Id(1), HackerNewsTestJson.Comment(ReplyBase + 1, Other, Story, Now.AddHours(-1), longText));
        User(Story);

        var distilled = await FetchAsync(Account(SourceProcessingMode.Distill), [Cursor(Id(0))]);
        var previewed = await FetchAsync(Account(SourceProcessingMode.NotifyOnly, previewEnabled: true), [Cursor(Id(0))]);
        var silent = await FetchAsync(Account(SourceProcessingMode.NotifyOnly, previewEnabled: false), [Cursor(Id(0))]);

        distilled.Messages.Single().BodyText.Length.ShouldBeGreaterThan(FieldLimits.NotifyPreviewMaxLength);
        previewed.Messages.Single().BodyText.ShouldNotBeEmpty();
        previewed.Messages.Single().BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        silent.Messages.Single().BodyText.ShouldBeEmpty();
    }

    [Test]
    public async Task A_reply_before_the_boundary_is_marked_backlog()
    {
        OwnStory(Story, Now.AddDays(-1), Range(1, 2));
        Reply(1, Story, Now.AddMinutes(-60));
        Reply(2, Story, Now.AddMinutes(-10));
        User(Story);

        var result = await FetchAsync(Account(boundary: Now.AddMinutes(-30)), [Cursor(Id(0))]);

        result.Messages.Select(message => message.IsChatBacklog).ShouldBe([true, false]);
    }

    [Test]
    public async Task A_null_user_writes_user_gone_and_keeps_the_cursor()
    {
        var cursors = new[] { Cursor("4000") };

        var result = await FetchAsync(Account(), cursors);

        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsUserGone);
        result.Cursors.ShouldBe(cursors);
        result.Messages.ShouldBeEmpty();
        result.SignInRequired.ShouldBeFalse();
        _api.Paths.ShouldBe([UserPath()]);
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.Found)]
    public async Task Any_non_200_writes_unavailable_and_never_sign_in_required(HttpStatusCode status)
    {
        _api.Answer(UserPath(), FakeHttpAnswer.WithStatus(status));
        var cursors = new[] { Cursor("4000") };

        var result = await FetchAsync(Account(), cursors);

        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsUnavailable);
        result.SignInRequired.ShouldBeFalse();
        result.Cursors.ShouldBe(cursors);
        LogShowsNoContent();
    }

    [Test]
    public async Task An_account_without_a_valid_user_name_reads_nothing()
    {
        var account = Account();
        account.ExternalUserId = "p g";

        var result = await FetchAsync(account);

        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsUnavailable);
        _api.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_time_limit_keeps_what_was_read_and_writes_time_limit()
    {
        using var cancellation = new CancellationTokenSource();
        OwnStory(Story, Now.AddDays(-1), Range(1, 3));
        Replies(1, 3, n => Now.AddHours(-5).AddMinutes(n));
        User(Story);
        _api.BeforeAnswer = async (request, _) =>
        {
            if (request.Path == ItemPath(ReplyBase + 2))
            {
                await cancellation.CancelAsync();
                cancellation.Token.ThrowIfCancellationRequested();
            }
        };

        var result = await FetchAsync(Account(), [Cursor(Id(0))], cancellation.Token);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ExternalId(1)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(1));
        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsTimeLimit);
    }

    [Test]
    public async Task A_time_limit_while_reading_own_items_keeps_the_cursor()
    {
        using var cancellation = new CancellationTokenSource();
        OwnStory(Story, Now.AddDays(-1), Range(1, 3));
        User(Story);
        _api.BeforeAnswer = async (request, _) =>
        {
            if (request.Path == ItemPath(Story))
            {
                await cancellation.CancelAsync();
                cancellation.Token.ThrowIfCancellationRequested();
            }
        };
        var cursors = new[] { Cursor("4000") };

        var result = await FetchAsync(Account(), cursors, cancellation.Token);

        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsTimeLimit);
    }

    [Test]
    public async Task A_cancellation_before_anything_was_read_keeps_the_cursors_and_writes_the_time_limit()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var cursors = new[] { Cursor("4000") };

        var result = await FetchAsync(Account(), cursors, cancellation.Token);

        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
        result.LastError.ShouldBe(SourceAccountErrors.HackerNewsTimeLimit);
        _api.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_waiting_reply_is_read_again_by_its_id()
    {
        Reply(1, Story, Now.AddHours(-1));

        var fetched = await _reader.FetchStoredAsync(Account(), MailboxCredential.None(), StoredRef(ExternalId(1)), NoIds, CancellationToken.None);

        fetched.Status.ShouldBe(ChatStoredStatus.Found);
        fetched.Message!.ExternalId.ShouldBe(ExternalId(1));
        fetched.Message.Subject.ShouldBe(Title);
        fetched.Message.BodyText.ShouldContain(TextMarker);
        _api.Paths.ShouldBe([ItemPath(ReplyBase + 1)]);
    }

    [TestCase("deleted")]
    [TestCase("moved")]
    [TestCase("null")]
    public async Task A_reply_that_was_deleted_or_moved_to_another_parent_is_gone(string shape)
    {
        switch (shape)
        {
            case "deleted":
                _api.SetItem(Id(1), HackerNewsTestJson.Comment(ReplyBase + 1, null, Story, Now.AddHours(-1), null, deleted: true));
                break;
            case "moved":
                Reply(1, 777, Now.AddHours(-1));
                break;
        }

        var fetched = await _reader.FetchStoredAsync(Account(), MailboxCredential.None(), StoredRef(ExternalId(1)), NoIds, CancellationToken.None);

        fetched.Status.ShouldBe(ChatStoredStatus.Gone);
    }

    [TestCase("5001")]
    [TestCase("5001:0")]
    [TestCase("x:1001")]
    public async Task A_malformed_external_id_is_failed_without_a_request(string externalId)
    {
        var fetched = await _reader.FetchStoredAsync(Account(), MailboxCredential.None(), StoredRef(externalId), NoIds, CancellationToken.None);

        fetched.Status.ShouldBe(ChatStoredStatus.Failed);
        _api.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_re_read_that_fails_is_failed_and_a_cancelled_one_unavailable()
    {
        _api.Answer(ItemPath(ReplyBase + 1), FakeHttpAnswer.WithStatus(HttpStatusCode.InternalServerError));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var failed = await _reader.FetchStoredAsync(Account(), MailboxCredential.None(), StoredRef(ExternalId(1)), NoIds, CancellationToken.None);
        var cancelled = await _reader.FetchStoredAsync(Account(), MailboxCredential.None(), StoredRef(ExternalId(1)), NoIds, cancellation.Token);

        failed.Status.ShouldBe(ChatStoredStatus.Failed);
        cancelled.Status.ShouldBe(ChatStoredStatus.Unavailable);
    }

    [Test]
    public void The_reader_is_the_one_for_hacker_news() => _reader.Kind.ShouldBe(SourceKind.HackerNews);

    private static long[] Range(int from, int count) => Enumerable.Range(from, count).Select(n => (long)(ReplyBase + n)).ToArray();

    private static string Id(int number) => (ReplyBase + number).ToString(CultureInfo.InvariantCulture);

    private static string ExternalId(int number) => HackerNewsId.BuildExternalId(Id(number), Story.ToString(CultureInfo.InvariantCulture));

    private static string UserPath() => FakeHackerNewsHttpHandler.UserPath(Owner);

    private static string ItemPath(long id) => FakeHackerNewsHttpHandler.ItemPath(id.ToString(CultureInfo.InvariantCulture));

    private void User(params long[] submitted) => _api.SetUser(Owner, HackerNewsTestJson.User(Owner, submitted));

    private void OwnStory(long id, DateTime created, params long[] kids) =>
        _api.SetItem(id.ToString(CultureInfo.InvariantCulture), HackerNewsTestJson.Story(id, Owner, created, Title, kids));

    private void Reply(int number, long parent, DateTime created) =>
        _api.SetItem(Id(number), HackerNewsTestJson.Comment(ReplyBase + number, Other, parent, created, TextMarker + " " + number));

    private void Replies(int from, int to, Func<int, DateTime> created)
    {
        for (var number = from; number <= to; number++)
        {
            Reply(number, Story, created(number));
        }
    }

    private void LogShowsNoContent()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { Owner, Other, TextMarker, "my-title-marker", Story.ToString(CultureInfo.InvariantCulture), Id(3) })
        {
            logged.ShouldNotContain(secret);
        }
    }

    private static SourceAccount Account(
        SourceProcessingMode mode = SourceProcessingMode.Distill, bool previewEnabled = true, DateTime? boundary = null) => new()
    {
        Id = AccountId, Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile, Host = string.Empty, ExternalUserId = Owner,
        UserName = Owner, ProcessingMode = mode, NotifyPreviewEnabled = previewEnabled, ChatBacklogBoundaryUtc = boundary, CreatedUtc = Now,
        IncludeBotMessages = true, ProtectedSecret = string.Empty,
    };

    private static ChatCursor Cursor(string lastId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.NotificationList, ConversationId = string.Empty,
        ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = lastId, LastActivityUtc = Now.AddDays(-1),
        LastPolledUtc = Now.AddMinutes(-5),
    };

    private static MessageRef StoredRef(string externalId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, ExternalId = externalId, Platform = MessagePlatform.HackerNews, Subject = Title,
        ChatContext = ChatContext.Reply, ReceivedUtc = Now.AddHours(-1),
    };

    private Task<ChatFetchResult> FetchAsync(
        SourceAccount account, IReadOnlyList<ChatCursor>? cursors = null, CancellationToken cancellationToken = default,
        IReadOnlySet<string>? known = null) =>
        _reader.FetchNewAsync(
            account, MailboxCredential.None(), SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode), cursors ?? [],
            known ?? NoIds, NoIds, cancellationToken);

    private HackerNewsChatReader CreateReader()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var http = new HttpClient(_api, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, HackerNewsApiConstants.ClientOptions);
            return http;
        });
        var client = new HackerNewsApiClient(factory, HackerNewsApiConstants.ClientOptions, new CapturingLogger<HackerNewsApiClient>(_logs));
        return new HackerNewsChatReader(client, new FixedClock(Now), new CapturingLogger<HackerNewsChatReader>(_logs));
    }
}
