// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Discourse reader against the in-memory forum: first read (window, three pages, selection), later reads (ids above the cursor,
/// paging, fallback when the cursor is not reached, the contiguous handled prefix, the per-pass cap), identity by post, modes, errors,
/// the time limit and the re-read of a stored post. Failing paths also check the log for content.
/// </summary>
[TestFixture]
public class DiscourseChatReaderTests
{
    private const string Host = "forum.example";
    private const string Key = "0123456789abcdef0123456789abcdef";
    private const string TextMarker = "post-text-marker-5d1e";
    private const int IdBase = 10000;
    private const int PostBase = 50000;
    private const int Cap = DiscourseDefaults.MaxNewMessagesPerPass;

    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly IReadOnlySet<string> NoIds = new HashSet<string>(StringComparer.Ordinal);

    private FakeDiscourseForum _forum = null!;
    private LogCapture _logs = null!;
    private DiscourseChatReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _forum = new FakeDiscourseForum();
        _logs = new LogCapture();
        _reader = CreateReader();
    }

    [TearDown]
    public void TearDown() => _forum.Dispose();

    [Test]
    public async Task A_first_read_takes_the_newest_addressed_items_and_reports_the_backlog_walked()
    {
        AddRange(1, 5, _ => Now.AddDays(-8));
        AddRange(6, 30, n => Now.AddHours(-100).AddMinutes(n));

        var result = await FetchAsync(Account());

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, Cap).Select(PostId).ToList());
        result.SkippedFirstRun.ShouldBe(5);
        result.BacklogWalked.ShouldBeTrue();
        result.LastError.ShouldBeNull();
        result.Cursors.Single().LastTs.ShouldBe(Id(30));
        _forum.ListRequests.Count.ShouldBe(1);
        _forum.PostRequests.Count.ShouldBe(Cap);
    }

    [Test]
    public async Task A_first_read_stops_at_three_pages_and_does_not_report_walked()
    {
        AddRange(1, 200, n => Now.AddHours(-100).AddMinutes(n));

        var result = await FetchAsync(Account());

        _forum.ListRequests.Select(request => request.Query["offset"]).ShouldBe(["0", "60", "120"]);
        result.BacklogWalked.ShouldBeFalse();
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(181, Cap).Select(PostId).ToList());
        result.SkippedFirstRun.ShouldBe(3 * DiscourseDefaults.PageSize - Cap);
        result.Cursors.Single().LastTs.ShouldBe(Id(200));
    }

    [Test]
    public async Task A_first_read_without_any_item_writes_no_watermark_beyond_what_was_seen()
    {
        var empty = await FetchAsync(Account());

        empty.Messages.ShouldBeEmpty();
        var row = empty.Cursors.Single();
        row.CursorKind.ShouldBe(ChatCursorKind.NotificationList);
        row.LastTs.ShouldBeNull();
        row.LastPolledUtc.ShouldBe(Now);
        empty.BacklogWalked.ShouldBeTrue();

        _forum.Add(Note(7, type: 5));
        var noiseOnly = await FetchAsync(Account());

        noiseOnly.Messages.ShouldBeEmpty();
        noiseOnly.Cursors.Single().LastTs.ShouldBe(Id(7));
        _forum.PostRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_first_read_ended_by_an_error_writes_no_cursor()
    {
        AddRange(1, 5, n => Now.AddHours(-2).AddMinutes(n));
        _forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 3), _ => FakeDiscourseForum.Status(HttpStatusCode.InternalServerError));

        var result = await FetchAsync(Account());

        result.LastError.ShouldBe(SourceAccountErrors.DiscourseUnavailable);
        result.Cursors.ShouldBeEmpty();
        result.BacklogWalked.ShouldBeFalse();
        result.Messages.Select(message => message.ExternalId).ShouldBe([PostId(1), PostId(2)]);
        LogShowsNoContent();
    }

    [Test]
    public async Task A_first_read_whose_list_fails_fetches_no_post_and_writes_no_cursor()
    {
        AddRange(1, 80, n => Now.AddHours(-3).AddMinutes(n));
        _forum.Handler.Enqueue(FakeDiscourseForum.ListPath, _forum.Answer(new FakeHttpRequest(
            HttpMethod.Get, new Uri("https://forum.example/"), FakeDiscourseForum.ListPath,
            new Dictionary<string, string> { ["offset"] = "0", ["limit"] = "60" }, string.Empty, null, null, new Dictionary<string, string>())));
        _forum.Handler.Enqueue(FakeDiscourseForum.ListPath, FakeDiscourseForum.Status(HttpStatusCode.TooManyRequests));

        var result = await FetchAsync(Account());

        result.LastError.ShouldBe(SourceAccountErrors.DiscourseRateLimited);
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBeEmpty();
        _forum.PostRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task Only_ids_above_the_cursor_are_taken_oldest_first()
    {
        AddRange(1, 15, n => Now.AddHours(-2).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, 5).Select(PostId).ToList());
        result.Messages.Select(message => message.ReceivedUtc).ShouldBeInOrder();
        var cursor = result.Cursors.Single();
        cursor.LastTs.ShouldBe(Id(15));
        cursor.LastActivityUtc.ShouldBe(Now.AddHours(-2).AddMinutes(15));
        result.BacklogWalked.ShouldBeFalse();
        _forum.ListRequests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_second_page_is_read_only_when_the_first_was_full_and_all_new()
    {
        AddRange(1, 80, n => Now.AddHours(-3).AddMinutes(n));

        var deep = await FetchAsync(Account(), [Cursor(Id(10))]);

        _forum.ListRequests.Count.ShouldBe(2);
        deep.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, Cap).Select(PostId).ToList());
        deep.Cursors.Single().LastTs.ShouldBe(Id(30));

        var shallow = await FetchAsync(Account(), [Cursor(Id(25))]);

        _forum.ListRequests.Count.ShouldBe(3);
        shallow.Messages.Select(message => message.ExternalId).First().ShouldBe(PostId(26));
    }

    [Test]
    public async Task Not_reaching_the_cursor_in_three_pages_falls_back_to_first_read_selection_and_counts_skipped()
    {
        AddRange(1, 200, n => Now.AddHours(-10).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(5))]);

        _forum.ListRequests.Count.ShouldBe(3);
        result.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(181, Cap).Select(PostId).ToList());
        result.SkippedFirstRun.ShouldBe(3 * DiscourseDefaults.PageSize - Cap);
        result.Cursors.Single().LastTs.ShouldBe(Id(200));
        result.BacklogWalked.ShouldBeFalse();
    }

    [Test]
    public async Task A_failure_on_a_post_stops_the_cursor_before_it()
    {
        AddRange(11, 15, n => Now.AddHours(-2).AddMinutes(n));
        _forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 13), _ => FakeDiscourseForum.Status(HttpStatusCode.BadGateway));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([PostId(11), PostId(12)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(12));
        result.LastError.ShouldBe(SourceAccountErrors.DiscourseUnavailable);
        _forum.PostRequests.Count.ShouldBe(3);
        LogShowsNoContent();
    }

    [Test]
    public async Task More_than_20_items_take_two_passes_in_order()
    {
        AddRange(11, 35, n => Now.AddHours(-2).AddMinutes(n));

        var first = await FetchAsync(Account(), [Cursor(Id(10))]);
        var second = await FetchAsync(Account(), first.Cursors);

        first.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(11, Cap).Select(PostId).ToList());
        first.Cursors.Single().LastTs.ShouldBe(Id(30));
        second.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(31, 5).Select(PostId).ToList());
        second.Cursors.Single().LastTs.ShouldBe(Id(35));
    }

    [Test]
    public async Task At_most_23_requests_are_made_in_one_pass()
    {
        AddRange(1, 200, n => Now.AddHours(-10).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(50))]);

        _forum.Handler.Requests.Count.ShouldBe(DiscourseDefaults.MaxListPages + DiscourseDefaults.MaxPostFetchesPerPass);
        result.Messages.Count.ShouldBe(Cap);
        result.Cursors.Single().LastTs.ShouldBe(Id(70));
    }

    [Test]
    public async Task Two_notifications_for_one_post_give_one_message_with_the_strongest_context()
    {
        _forum.Add(Note(11, type: 1, post: 900));
        _forum.Add(Note(12, type: 2, post: 900));
        _forum.Add(Note(13, type: 6, post: 901));
        _forum.Add(Note(14, type: 3, post: 901));
        _forum.AddPost(900);
        _forum.AddPost(901);

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => (message.ExternalId, message.ChatContext)).ShouldBe(
            [("900", ChatContext.Reply), ("901", ChatContext.DirectMessage)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(14));
        _forum.PostRequests.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_known_post_id_is_skipped_without_a_request()
    {
        AddRange(11, 13, n => Now.AddHours(-2).AddMinutes(n));

        var result = await FetchAsync(Account(), [Cursor(Id(10))], known: new HashSet<string>(StringComparer.Ordinal) { PostId(12) });

        result.Messages.Select(message => message.ExternalId).ShouldBe([PostId(11), PostId(13)]);
        _forum.PostRequests.Select(request => request.Path).ShouldNotContain(FakeDiscourseForum.PostPath(PostBase + 12));
        result.Cursors.Single().LastTs.ShouldBe(Id(13));
    }

    [Test]
    public async Task A_collapsed_reply_notification_reads_the_newest_post()
    {
        _forum.Add(Note(11, type: 2, post: 7777, displayName: "3 replies"));
        _forum.AddPost(7777, raw: "the newest reply " + TextMarker);

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        var message = result.Messages.Single();
        message.ExternalId.ShouldBe("7777");
        message.BodyText.ShouldContain("the newest reply");
        message.SenderName.ShouldBe("alice");
        _forum.PostRequests.Single().Path.ShouldBe("posts/7777.json");
    }

    [TestCase("owner")]
    [TestCase("Owner")]
    public async Task An_item_by_the_owner_himself_is_noise(string author)
    {
        _forum.Add(Note(11, author: author));
        AddRange(12, 12, n => Now.AddHours(-1));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([PostId(12)]);
        _forum.PostRequests.Select(request => request.Path).ShouldBe([FakeDiscourseForum.PostPath(PostBase + 12)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(12));
    }

    [Test]
    public async Task Notify_only_without_preview_fetches_no_post()
    {
        AddRange(11, 13, n => Now.AddHours(-2).AddMinutes(n));

        var result = await FetchAsync(Account(SourceProcessingMode.NotifyOnly, previewEnabled: false), [Cursor(Id(10))]);

        _forum.PostRequests.ShouldBeEmpty();
        result.Messages.Count.ShouldBe(3);
        result.Messages.ShouldAllBe(message => message.BodyText.Length == 0 && message.SenderName == "alice" && message.SenderAddress == "alice");
        result.Messages.ShouldAllBe(message => message.Subject == "Topic title");
        result.Messages.ShouldAllBe(message => message.Platform == MessagePlatform.Discourse);
        result.Cursors.Single().LastTs.ShouldBe(Id(13));
    }

    [Test]
    public async Task Notify_only_without_preview_takes_at_most_20_in_a_pass()
    {
        AddRange(11, 40, n => Now.AddHours(-2).AddMinutes(n));

        var result = await FetchAsync(Account(SourceProcessingMode.NotifyOnly, previewEnabled: false), [Cursor(Id(10))]);

        result.Messages.Count.ShouldBe(Cap);
        result.Cursors.Single().LastTs.ShouldBe(Id(30));
    }

    [Test]
    public async Task A_notify_only_account_with_preview_reads_the_post_for_a_short_preview()
    {
        _forum.Add(Note(11));
        _forum.AddPost(PostBase + 11, raw: new string('w', 2000));

        var result = await FetchAsync(Account(SourceProcessingMode.NotifyOnly), [Cursor(Id(10))]);

        result.Messages.Single().BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        _forum.PostRequests.Count.ShouldBe(1);
    }

    [Test]
    public async Task Distill_mode_hands_out_the_raw_text_cleaned_and_capped()
    {
        _forum.Add(Note(11));
        _forum.AddPost(PostBase + 11, userName: "bob", raw: "Line one\u0007\nLine two " + TextMarker + new string('z', 5000));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        var message = result.Messages.Single();
        message.BodyText.Length.ShouldBeLessThanOrEqualTo(DiscourseDefaults.MaxBodyChars);
        message.BodyText.ShouldStartWith("Line one\nLine two");
        message.BodyText.ShouldNotContain("\u0007");
        message.SenderName.ShouldBe("bob");
        message.SenderAddress.ShouldBe("bob");
        message.ChatContext.ShouldBe(ChatContext.Mention);
        message.IsFromBot.ShouldBeFalse();
        message.Subject.ShouldBe("Topic title");
    }

    [Test]
    public async Task A_hidden_post_without_raw_gives_an_empty_text_label()
    {
        _forum.Add(Note(11));
        _forum.AddPost(PostBase + 11, raw: null);

        var message = (await FetchAsync(Account(), [Cursor(Id(10))])).Messages.Single();

        message.BodyText.ShouldBeEmpty();
        message.ContentLabel.ShouldBe(NotifyPreviewLabels.Other);
    }

    [Test]
    public async Task A_403_invalid_access_on_the_list_is_sign_in_required_and_moves_nothing()
    {
        AddRange(11, 13, n => Now.AddHours(-2));
        _forum.Handler.On(FakeDiscourseForum.ListPath, _ => FakeDiscourseForum.Status(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("invalid_access")));
        IReadOnlyList<ChatCursor> cursors = [Cursor(Id(10))];

        var result = await FetchAsync(Account(), cursors);

        result.SignInRequired.ShouldBeTrue();
        result.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
        _forum.PostRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_403_of_another_kind_on_the_list_is_unavailable_and_moves_nothing()
    {
        _forum.Handler.On(FakeDiscourseForum.ListPath, _ => FakeDiscourseForum.Status(HttpStatusCode.Forbidden, "<html>waf</html>"));
        IReadOnlyList<ChatCursor> cursors = [Cursor(Id(10))];

        var result = await FetchAsync(Account(), cursors);

        result.SignInRequired.ShouldBeFalse();
        result.LastError.ShouldBe(SourceAccountErrors.DiscourseUnavailable);
        result.Cursors.ShouldBe(cursors);
    }

    [Test]
    public async Task A_429_writes_rate_limited_and_keeps_what_was_read()
    {
        AddRange(11, 15, n => Now.AddHours(-2).AddMinutes(n));
        _forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 13), _ => FakeDiscourseForum.Status(HttpStatusCode.TooManyRequests));

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.LastError.ShouldBe(SourceAccountErrors.DiscourseRateLimited);
        result.Messages.Select(message => message.ExternalId).ShouldBe([PostId(11), PostId(12)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(12));
    }

    [Test]
    public async Task A_429_on_the_list_moves_nothing()
    {
        AddRange(11, 80, n => Now.AddHours(-2).AddMinutes(n));
        _forum.Handler.Enqueue(FakeDiscourseForum.ListPath, _forum.Answer(new FakeHttpRequest(
            HttpMethod.Get, new Uri("https://forum.example/"), FakeDiscourseForum.ListPath,
            new Dictionary<string, string> { ["offset"] = "0", ["limit"] = "60" }, string.Empty, null, null, new Dictionary<string, string>())));
        _forum.Handler.Enqueue(FakeDiscourseForum.ListPath, FakeDiscourseForum.Status(HttpStatusCode.TooManyRequests));
        IReadOnlyList<ChatCursor> cursors = [Cursor(Id(10))];

        var result = await FetchAsync(Account(), cursors);

        result.LastError.ShouldBe(SourceAccountErrors.DiscourseRateLimited);
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
        _forum.PostRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_deleted_or_invisible_post_404_is_noise()
    {
        _forum.Add(Note(11));
        _forum.Add(Note(12));
        _forum.Add(Note(13));
        _forum.AddPost(PostBase + 11);
        _forum.AddPost(PostBase + 13);

        var result = await FetchAsync(Account(), [Cursor(Id(10))]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([PostId(11), PostId(13)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(13));
        result.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_403_on_a_post_stops_the_pass_and_keeps_the_cursor_before_it()
    {
        AddRange(11, 13, n => Now.AddHours(-2).AddMinutes(n));
        _forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 12), _ => FakeDiscourseForum.Status(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("not_logged_in")));

        var other = await FetchAsync(Account(), [Cursor(Id(10))]);

        other.LastError.ShouldBe(SourceAccountErrors.DiscourseUnavailable);
        other.Messages.Select(message => message.ExternalId).ShouldBe([PostId(11)]);
        other.Cursors.Single().LastTs.ShouldBe(Id(11));

        _forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 12), _ => FakeDiscourseForum.Status(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("invalid_access")));
        IReadOnlyList<ChatCursor> cursors = [Cursor(Id(10))];

        var refused = await FetchAsync(Account(), cursors);

        refused.SignInRequired.ShouldBeTrue();
        refused.Cursors.ShouldBe(cursors);
        refused.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task The_time_limit_keeps_what_was_read_and_writes_time_limit()
    {
        AddRange(11, 15, n => Now.AddHours(-2).AddMinutes(n));
        using var cancellation = new CancellationTokenSource();
        _forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 13), _ =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        });

        var result = await FetchAsync(Account(), [Cursor(Id(10))], cancellation.Token);

        result.LastError.ShouldBe(SourceAccountErrors.DiscourseTimeLimit);
        result.Messages.Select(message => message.ExternalId).ShouldBe([PostId(11), PostId(12)]);
        result.Cursors.Single().LastTs.ShouldBe(Id(12));
    }

    [Test]
    public async Task A_cancellation_before_anything_was_read_keeps_the_cursor_and_writes_the_time_limit()
    {
        AddRange(11, 13, n => Now.AddHours(-2));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        IReadOnlyList<ChatCursor> cursors = [Cursor(Id(10))];

        var result = await FetchAsync(Account(), cursors, cancellation.Token);

        result.LastError.ShouldBe(SourceAccountErrors.DiscourseTimeLimit);
        result.Messages.ShouldBeEmpty();
        result.Cursors.ShouldBe(cursors);
    }

    [TestCase("Forum.Example")]
    [TestCase("forum.example/")]
    [TestCase("localhost")]
    [TestCase("")]
    public async Task A_stored_host_that_is_not_normalised_sends_nothing(string host)
    {
        AddRange(11, 13, n => Now.AddHours(-2));
        var account = Account();
        account.Host = host;
        IReadOnlyList<ChatCursor> cursors = [Cursor(Id(10))];

        var result = await FetchAsync(account, cursors);

        _forum.Handler.Requests.ShouldBeEmpty();
        result.LastError.ShouldBe(SourceAccountErrors.DiscourseUnavailable);
        result.Cursors.ShouldBe(cursors);
        result.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_waiting_post_is_read_again_by_its_id()
    {
        _forum.AddPost(PostBase + 11, userName: "bob", raw: "again " + TextMarker);

        var stored = await _reader.FetchStoredAsync(Account(), Credential(), StoredRef(PostId(11)), NoIds, CancellationToken.None);

        stored.Status.ShouldBe(ChatStoredStatus.Found);
        var message = stored.Message!;
        message.ExternalId.ShouldBe(PostId(11));
        message.Subject.ShouldBe("Stored topic");
        message.ChatContext.ShouldBe(ChatContext.Reply);
        message.ReceivedUtc.ShouldBe(Now.AddHours(-3));
        message.BodyText.ShouldStartWith("again");
        message.SenderName.ShouldBe("bob");
        message.Platform.ShouldBe(MessagePlatform.Discourse);
        _forum.PostRequests.Single().Headers["User-Api-Key"].ShouldBe(Key);
    }

    [Test]
    public async Task An_ai_excluded_stored_post_gives_only_a_preview()
    {
        _forum.AddPost(PostBase + 11, raw: new string('w', 2000));
        var reference = StoredRef(PostId(11));
        reference.ExcludedFromAi = true;

        var stored = await _reader.FetchStoredAsync(Account(), Credential(), reference, NoIds, CancellationToken.None);

        stored.Message!.BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
    }

    [Test]
    public async Task A_gone_post_is_gone()
    {
        var gone = await _reader.FetchStoredAsync(Account(), Credential(), StoredRef(PostId(11)), NoIds, CancellationToken.None);
        _forum.Handler.OnJson(FakeDiscourseForum.PostPath(PostBase + 12), DiscourseTestJson.Post(PostBase + 12, deletedAt: "2026-12-01T09:00:00Z"));
        var deleted = await _reader.FetchStoredAsync(Account(), Credential(), StoredRef(PostId(12)), NoIds, CancellationToken.None);
        _forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 13), _ => FakeDiscourseForum.Status(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("invalid_access")));
        var refused = await _reader.FetchStoredAsync(Account(), Credential(), StoredRef(PostId(13)), NoIds, CancellationToken.None);
        _forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 14), _ => FakeDiscourseForum.Status(HttpStatusCode.TooManyRequests));
        var limited = await _reader.FetchStoredAsync(Account(), Credential(), StoredRef(PostId(14)), NoIds, CancellationToken.None);

        gone.Status.ShouldBe(ChatStoredStatus.Gone);
        deleted.Status.ShouldBe(ChatStoredStatus.Gone);
        refused.Status.ShouldBe(ChatStoredStatus.SignInRequired);
        limited.Status.ShouldBe(ChatStoredStatus.Unavailable);
    }

    [TestCase("")]
    [TestCase("0")]
    [TestCase("12a")]
    [TestCase("10001:50001")]
    public async Task A_malformed_external_id_is_failed_without_a_request(string externalId)
    {
        var stored = await _reader.FetchStoredAsync(Account(), Credential(), StoredRef(externalId), NoIds, CancellationToken.None);

        stored.Status.ShouldBe(ChatStoredStatus.Failed);
        _forum.Handler.Requests.ShouldBeEmpty();
    }

    private void LogShowsNoContent()
    {
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(Key);
        logged.ShouldNotContain(TextMarker);
        logged.ShouldNotContain(PostId(13));
        logged.ShouldNotContain("alice");
    }

    private static string Id(int number) => (IdBase + number).ToString(CultureInfo.InvariantCulture);

    private static string PostId(int number) => (PostBase + number).ToString(CultureInfo.InvariantCulture);

    private static string Iso(DateTime utc) => utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static JsonObject Note(
        int number, int type = 1, long? post = null, DateTime? created = null, string author = "alice", string displayName = "alice") =>
        DiscourseTestJson.NotificationNode(
            IdBase + number, type, post ?? PostBase + number, author, "Topic title", Iso(created ?? Now.AddHours(-1).AddSeconds(number)),
            displayName);

    private void AddRange(int from, int to, Func<int, DateTime> created)
    {
        for (var number = from; number <= to; number++)
        {
            _forum.Add(Note(number, created: created(number)));
            _forum.AddPost(PostBase + number, raw: $"Hello {number} {TextMarker}");
        }
    }

    private static SourceAccount Account(SourceProcessingMode mode = SourceProcessingMode.Distill, bool previewEnabled = true) => new()
    {
        Id = AccountId, Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, Host = Host, UseSsl = true,
        Port = NetworkDefaults.HttpsPort, ExternalUserId = "7", ExternalTeamId = "fedcba9876543210fedcba9876543210", UserName = "owner",
        ProcessingMode = mode, NotifyPreviewEnabled = previewEnabled, CreatedUtc = Now, IncludeBotMessages = true, ProtectedSecret = "protected",
    };

    private static MailboxCredential Credential() => MailboxCredential.AccessToken(Key);

    private static ChatCursor Cursor(string lastId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.NotificationList, ConversationId = string.Empty,
        ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = lastId, LastActivityUtc = Now.AddDays(-1), LastPolledUtc = Now.AddMinutes(-5),
    };

    private static MessageRef StoredRef(string externalId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, ExternalId = externalId, Platform = MessagePlatform.Discourse,
        Subject = "Stored topic", ChatContext = ChatContext.Reply, ReceivedUtc = Now.AddHours(-3),
    };

    private Task<ChatFetchResult> FetchAsync(
        SourceAccount account, IReadOnlyList<ChatCursor>? cursors = null, CancellationToken cancellationToken = default, IReadOnlySet<string>? known = null) =>
        _reader.FetchNewAsync(
            account, Credential(), SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode), cursors ?? [], known ?? NoIds, NoIds,
            cancellationToken);

    private DiscourseChatReader CreateReader()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var guard = new ReadOnlyRequestGuardHandler(DiscourseApiPaths.AllowList, DiscourseApiPaths.NoQueryKeys) { InnerHandler = _forum.Handler };
            var http = new HttpClient(guard, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, DiscourseApiConstants.ClientOptions);
            return http;
        });
        var client = new DiscourseApiClient(factory, DiscourseApiConstants.ClientOptions, new CapturingLogger<DiscourseApiClient>(_logs));
        return new DiscourseChatReader(client, new FixedClock(Now), new CapturingLogger<DiscourseChatReader>(_logs));
    }
}
