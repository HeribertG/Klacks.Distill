// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Steps A to E of design section 3.3 against the fake Slack. Times are minutes before a fixed now. The account has no backlog
/// boundary, so every read is its first pass attempt (boundary now, everything older is backlog within the budget); a test that wants
/// "a later pass" with messages after the boundary gives the account a closed backlog boundary before its messages.
/// </summary>
[TestFixture]
public class SlackChatReaderTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string TextMarker = "message-text-marker-7b8c";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string Bob = "U0BOBB01";
    private const string Carl = "U0CARL01";
    private const string Dora = "U0DORA01";
    private const string DirectChannel = "D0CONV01";
    private const string Channel = "C0CHAN01";
    private const string MentionQueryStart = "<@U0SELF01>";
    private const string OwnQueryStart = "from:";
    private const string AppUser = "U0APPBOT";
    private const string AppBot = "B0APP001";
    private const string AppUserName = "CI Bot";
    private const string AppDirectChannel = "D0APP001";
    private const string HookUser = "U0HOOKUS";
    private const string HookBot = "B0HOOK01";
    private const string HookDirectChannel = "D0HOOK01";
    private const string Slackbot = "USLACKBOT";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly IReadOnlySet<string> NoIds = new HashSet<string>(StringComparer.Ordinal);

    private readonly Dictionary<string, Func<FakeSlackRequest, FakeSlackAnswer>> _histories = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<FakeSlackRequest, FakeSlackAnswer>> _replies = new(StringComparer.Ordinal);

    private FakeSlackHttpHandler _slack = null!;
    private LogCapture _logs = null!;
    private SlackChatReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _histories.Clear();
        _replies.Clear();
        _slack = new FakeSlackHttpHandler();
        _logs = new LogCapture();
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null));
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1));
        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(request.Form["user"] == AppUser
            ? SlackJson.User(null, AppUserName, "cibot", isBot: true)
            : SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        _slack.On(SlackApiMethods.ConversationsHistory, request =>
            _histories.TryGetValue(request.Form["channel"], out var answer) ? answer(request) : FakeSlackAnswer.Json(SlackJson.History(null)));
        _slack.On(SlackApiMethods.ConversationsReplies, request =>
            _replies.TryGetValue(request.Form["channel"], out var answer) ? answer(request) : FakeSlackAnswer.Json(SlackJson.Replies()));
        _reader = CreateReader();
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task Direct_messages_arrive_oldest_first_with_names_context_and_an_advanced_cursor()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel,
            Message(1, Anna, "third " + TextMarker),
            Message(2, Self, "mine"),
            Message(3, Anna, "first"),
            Message(4, null, "bot says", botId: "B0BOT001"),
            Message(5, null, "edited", subtype: "message_changed"));
        var conversation = ConversationCursor(DirectChannel, lastMinutesAgo: 10);

        var result = await FetchAsync([conversation, MentionCursor(60)], includeBots: false);

        result.Messages.Select(message => message.BodyText).ShouldBe(["first", "third " + TextMarker]);
        var first = result.Messages[0];
        first.ExternalId.ShouldBe($"{DirectChannel}:{Ts(3)}");
        first.Uid.ShouldBe(0);
        first.SenderName.ShouldBe($"Name {Anna}");
        first.SenderAddress.ShouldBe(Anna);
        first.Subject.ShouldBe($"Name {Anna}");
        first.ReceivedUtc.ShouldBe(Now.AddMinutes(-3));
        first.Platform.ShouldBe(MessagePlatform.Slack);
        first.ChatContext.ShouldBe(ChatContext.DirectMessage);
        result.Messages[1].Context.ShouldBe(
        [
            new ChatContextLine($"{DirectChannel}:{Ts(3)}", $"Name {Anna}", "first"),
            new ChatContextLine($"{DirectChannel}:{Ts(2)}", $"Name {Self}", "mine"),
        ]);
        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Single().Form["oldest"].ShouldBe(Ts(10));
        var stored = result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Conversation);
        stored.Id.ShouldBe(conversation.Id);
        stored.LastTs.ShouldBe(Ts(1));
        stored.LastPolledUtc.ShouldBe(Now);
        stored.LastActivityUtc.ShouldBe(Now.AddMinutes(-1));
        stored.ConversationLabel.ShouldBe($"Name {Anna}");
        result.LastError.ShouldBeNull();
        result.SignInRequired.ShouldBeFalse();
    }

    [Test]
    public async Task An_unresolved_name_leaves_the_sender_name_empty_keeps_the_id_as_address_and_keeps_the_stored_label()
    {
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.RateLimited(120));
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Anna, "hello"));
        var conversation = ConversationCursor(DirectChannel, lastMinutesAgo: 10);
        conversation.ConversationLabel = "Anna Stored";

        var result = await FetchAsync([conversation, MentionCursor(60)]);

        var message = result.Messages.Single();
        message.SenderName.ShouldBeEmpty();
        message.SenderAddress.ShouldBe(Anna);
        message.Subject.ShouldBe("Anna Stored");
        result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Conversation).ConversationLabel.ShouldBe("Anna Stored");
    }

    [Test]
    public async Task A_group_message_leaves_the_reader_without_a_label_and_its_cursor_has_none()
    {
        Conversations(SlackJson.Mpim("G0GROUP1"));
        History("G0GROUP1", Message(2, Anna, "hello group"));

        var result = await FetchAsync([MentionCursor(60)]);

        result.Messages.Single().ChatContext.ShouldBe(ChatContext.GroupMessage);
        result.Messages.Single().Subject.ShouldBeEmpty();
        result.Cursors.Single(cursor => cursor.ConversationId == "G0GROUP1").ConversationLabel.ShouldBeEmpty();
    }

    [Test]
    public async Task A_direct_message_partner_without_a_resolved_name_gets_an_empty_label_never_the_raw_id()
    {
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.RateLimited(120));
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Anna, "hello"));

        var result = await FetchAsync([MentionCursor(60)]);

        var message = result.Messages.Single();
        message.Subject.ShouldBeEmpty();
        message.SenderName.ShouldBeEmpty();
        message.SenderAddress.ShouldBe(Anna);
        result.Cursors.Single(cursor => cursor.ConversationId == DirectChannel).ConversationLabel.ShouldBeEmpty();
        result.Cursors.ShouldAllBe(cursor => !cursor.ConversationLabel.Contains(Anna));
    }

    [Test]
    public async Task A_channel_without_a_name_gets_an_empty_label_never_the_channel_id()
    {
        Conversations();
        Search(mention: [SlackJson.Match(Channel, string.Empty, Ts(2), Bob, "hey")]);
        Replies(Channel, Message(5, Bob, "parent", threadMinutesAgo: 5, replyCount: 1), Message(2, Bob, "hey", threadMinutesAgo: 5));

        var result = await FetchAsync([MentionCursor(60)]);

        var mention = result.Messages.Single();
        mention.Subject.ShouldBeEmpty();
        mention.Subject.ShouldNotContain(Channel);
        result.Cursors.Where(cursor => cursor.CursorKind == ChatCursorKind.Thread).ShouldAllBe(cursor => cursor.ConversationLabel.Length == 0);
    }

    [Test]
    public async Task In_notify_only_mode_only_the_preview_and_no_context_leave_the_reader()
    {
        var longText = "Anfang " + string.Join(' ', Enumerable.Repeat("wort", 100)) + " " + TextMarker;
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel,
            Message(1, Anna, longText),
            Message(2, Anna, "  kurz\n\nund  knapp "),
            Message(3, Anna, string.Empty, subtype: "file_share", fileMimeType: "image/jpeg"));

        var result = await FetchAsync([MentionCursor(60)], SourceProcessingMode.NotifyOnly);

        result.Messages.Select(message => message.BodyText).ShouldBe(["preview.photo", "kurz und knapp", NotifyPreview.Build(longText)]);
        result.Messages[2].BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        result.Messages[2].BodyText.ShouldNotContain(TextMarker);
        result.Messages.ShouldAllBe(message => message.Context!.Count == 0);
    }

    [Test]
    public async Task In_distill_mode_a_message_without_text_carries_its_label_key_besides_the_empty_body()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(1, Anna, string.Empty, subtype: "file_share", fileMimeType: "audio/ogg"), Message(2, Anna, "text"));

        var result = await FetchAsync([MentionCursor(60)]);

        result.Messages.Select(message => message.ContentLabel).ShouldBe([null, NotifyPreviewLabels.Voice]);
        result.Messages[1].BodyText.ShouldBeEmpty();
    }

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    public async Task Slack_markup_is_replaced_and_no_raw_user_or_channel_id_leaves_the_reader(SourceProcessingMode mode)
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel,
            Message(1, Anna, "frag <@U0BOBB01> in <#C0CHAN99|ops> und <#C0CHAN98>, <!here>: <https://x.example/a|doc>"),
            Message(2, Anna, "vorher <@U0BOBB01>"));

        var result = await FetchAsync([MentionCursor(60)], mode);

        var texts = result.Messages.Select(message => message.BodyText)
            .Concat(result.Messages.SelectMany(message => message.Context!.Select(line => line.Text)))
            .ToList();
        texts.ShouldAllBe(text => !text.Contains(Bob) && !text.Contains("C0CHAN99") && !text.Contains("C0CHAN98") && !text.Contains('<'));
        result.Messages.Last().BodyText.ShouldBe("frag @someone in #ops und #channel, @here: doc (https://x.example/a)");
    }

    [Test]
    public async Task In_notify_only_mode_with_the_preview_switched_off_no_text_leaves_the_reader()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(1, Anna, "secret " + TextMarker));

        var result = await FetchAsync([MentionCursor(60)], SourceProcessingMode.NotifyOnly, previewEnabled: false);

        result.Messages.Single().BodyText.ShouldBeEmpty();
        result.Messages.Single().Context!.ShouldBeEmpty();
    }

    [Test]
    public async Task The_first_pass_keeps_the_newest_fifty_and_moves_the_cursor_past_the_rest()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        HistoryOf(DirectChannel, Enumerable.Range(1, 60).ToList());

        var result = await FetchAsync([]);

        result.Messages.Count.ShouldBe(SlackDefaults.MaxNewMessagesPerPass);
        result.Messages[0].ExternalId.ShouldBe($"{DirectChannel}:{Ts(50)}");
        result.Messages[^1].ExternalId.ShouldBe($"{DirectChannel}:{Ts(1)}");
        result.SkippedFirstRun.ShouldBe(10);
        result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Conversation).LastTs.ShouldBe(Ts(1));
    }

    [Test]
    public async Task Later_passes_keep_the_oldest_fifty_and_the_rest_comes_next_time()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        HistoryOf(DirectChannel, Enumerable.Range(1, 60).ToList());

        var first = await FetchAsync([ConversationCursor(DirectChannel, 100), MentionCursor(100)], closedBacklogMinutesAgo: 100);
        var firstLastTs = first.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Conversation).LastTs;
        var second = await FetchAsync(first.Cursors, closedBacklogMinutesAgo: 100);

        first.Messages.Count.ShouldBe(SlackDefaults.MaxNewMessagesPerPass);
        first.Messages[0].ExternalId.ShouldBe($"{DirectChannel}:{Ts(60)}");
        first.SkippedFirstRun.ShouldBe(0);
        firstLastTs.ShouldBe(Ts(11));
        second.Messages.Select(message => message.ExternalId).ShouldBe(Enumerable.Range(1, 10).Reverse().Select(minutes => $"{DirectChannel}:{Ts(minutes)}"));
    }

    [Test]
    public async Task Conversations_beyond_the_call_cap_are_polled_first_in_the_next_pass()
    {
        var ids = Enumerable.Range(1, 70).Select(number => $"D0C{number:D5}").ToList();
        Conversations(ids.Select(id => SlackJson.Im(id, Anna)).ToArray());

        var first = await FetchAsync([]);
        var polledFirst = _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Select(request => request.Form["channel"]).ToHashSet();
        var requestsBefore = _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Count;
        await FetchAsync(first.Cursors);
        var polledSecond = _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Skip(requestsBefore).Select(request => request.Form["channel"]).ToHashSet();

        polledFirst.Count.ShouldBe(SlackDefaults.MaxConversationCallsPerPass);
        ids.Where(id => !polledFirst.Contains(id)).ShouldAllBe(id => polledSecond.Contains(id));
    }

    [Test]
    public async Task A_thread_in_a_direct_message_is_followed_and_its_replies_are_thread_replies()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(5, Anna, "parent", threadMinutesAgo: 5, replyCount: 1));
        Replies(DirectChannel, Message(5, Anna, "parent", threadMinutesAgo: 5, replyCount: 1), Message(2, Anna, "reply", threadMinutesAgo: 5));

        var result = await FetchAsync([ConversationCursor(DirectChannel, 10), MentionCursor(60)]);

        result.Messages.Select(message => message.ChatContext).ShouldBe([ChatContext.DirectMessage, ChatContext.ThreadReply]);
        var reply = result.Messages[1];
        reply.Subject.ShouldBe($"Name {Anna} (Thread)");
        reply.ThreadTs.ShouldBe(Ts(5));
        result.Messages[0].ThreadTs.ShouldBeNull();
        reply.Context.ShouldBe([new ChatContextLine($"{DirectChannel}:{Ts(5)}", $"Name {Anna}", "parent")]);
        var thread = result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Thread);
        thread.ConversationId.ShouldBe(DirectChannel);
        thread.ThreadTs.ShouldBe(Ts(5));
        thread.FollowUntilUtc.ShouldBe(Now.AddDays(SlackDefaults.ThreadFollowDays));
        thread.LastTs.ShouldBe(Ts(2));
        var request = _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Single();
        request.Form["ts"].ShouldBe(Ts(5));
        request.Form["oldest"].ShouldBe(Ts(5));
    }

    [Test]
    public async Task A_mention_in_a_channel_thread_is_found_by_search_with_its_context_and_the_thread_is_followed()
    {
        Search(mention: [SlackJson.Match(Channel, "general", Ts(3), Bob, "hey <@U0SELF01> " + TextMarker)]);
        Replies(Channel,
            Message(10, "U0CARL01", "parent", threadMinutesAgo: 10, replyCount: 2),
            Message(6, "U0DORA01", "earlier reply", threadMinutesAgo: 10),
            Message(3, Bob, "hey <@U0SELF01> " + TextMarker, threadMinutesAgo: 10));

        var result = await FetchAsync([MentionCursor(30)]);

        var mention = result.Messages.Single();
        mention.ChatContext.ShouldBe(ChatContext.Mention);
        mention.Subject.ShouldBe("#general (Thread)");
        mention.ThreadTs.ShouldBe(Ts(10));
        mention.SenderAddress.ShouldBe(Bob);
        mention.Context.ShouldBe(
        [
            new ChatContextLine($"{Channel}:{Ts(10)}", "Name U0CARL01", "parent"),
            new ChatContextLine($"{Channel}:{Ts(6)}", "Name U0DORA01", "earlier reply"),
        ]);
        _slack.RequestsFor(SlackApiMethods.SearchMessages).First().Form["query"].ShouldBe("<@U0SELF01> after:2026-11-26");
        var thread = result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Thread);
        thread.ThreadTs.ShouldBe(Ts(10));
        thread.ConversationLabel.ShouldBe("#general");
        thread.FollowUntilUtc.ShouldBe(Now.AddMinutes(-3).AddDays(SlackDefaults.ThreadFollowDays));
        result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.MentionSearch).LastTs.ShouldBe(Ts(3));
    }

    [Test]
    public async Task A_mention_already_stored_is_skipped_without_a_replies_call()
    {
        Search(mention: [SlackJson.Match(Channel, "general", Ts(3), Bob, "hey")]);

        var result = await FetchAsync([MentionCursor(30)], known: [$"{Channel}:{Ts(3)}"]);

        result.Messages.ShouldBeEmpty();
        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).ShouldBeEmpty();
        result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.MentionSearch).LastTs.ShouldBe(Ts(3));
    }

    [Test]
    public async Task Own_messages_register_the_threads_he_writes_in_for_a_week_and_his_own_posts_for_a_day()
    {
        Search(own: [SlackJson.Match(Channel, "general", Ts(8), Self, "my reply"), SlackJson.Match("C0CHAN02", "random", Ts(4), Self, "my post")]);
        Replies(Channel, Message(20, Anna, "their question", threadMinutesAgo: 20, replyCount: 3));
        Replies("C0CHAN02", Message(4, Self, "my post"));

        var result = await FetchAsync([MentionCursor(30)]);

        result.Messages.ShouldBeEmpty();
        var thread = result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Thread && cursor.ConversationId == Channel);
        thread.ThreadTs.ShouldBe(Ts(20));
        thread.ConversationLabel.ShouldBe("#general");
        thread.FollowUntilUtc.ShouldBe(Now.AddMinutes(-8).AddDays(SlackDefaults.ThreadFollowDays));
        var ownPost = result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Thread && cursor.ConversationId == "C0CHAN02");
        ownPost.ThreadTs.ShouldBe(Ts(4));
        ownPost.ConversationLabel.ShouldBe("#random");
        ownPost.FollowUntilUtc.ShouldBe(Now.AddMinutes(-4).AddDays(SlackDefaults.OwnPostFollowDays));
        _slack.RequestsFor(SlackApiMethods.ConversationsReplies)
            .Where(request => request.Form["limit"] == "1")
            .Select(request => request.Form["channel"])
            .ShouldBe([Channel, "C0CHAN02"]);
    }

    [Test]
    public async Task An_expired_thread_is_dropped_without_a_call()
    {
        var expired = ThreadCursor(Channel, threadMinutesAgo: 9000, lastMinutesAgo: 8000, followUntil: Now.AddMinutes(-1));

        var result = await FetchAsync([expired, MentionCursor(30)]);

        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).ShouldBeEmpty();
        result.Cursors.ShouldNotContain(cursor => cursor.Id == expired.Id);
    }

    [Test]
    public async Task A_thread_that_is_gone_is_dropped()
    {
        var gone = ThreadCursor(Channel, threadMinutesAgo: 90, lastMinutesAgo: 30, followUntil: Now.AddDays(1));
        _replies[Channel] = _ => FakeSlackAnswer.Error("thread_not_found");

        var result = await FetchAsync([gone, MentionCursor(30)]);

        result.Cursors.ShouldNotContain(cursor => cursor.Id == gone.Id);
        result.LastError.ShouldBeNull();
    }

    [Test]
    public async Task When_search_is_not_allowed_direct_messages_still_arrive_and_the_account_says_so()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(1, Anna, "still here"));
        _slack.On(SlackApiMethods.SearchMessages, _ => FakeSlackAnswer.Error("missing_scope"));

        var result = await FetchAsync([MentionCursor(30)]);

        result.Messages.Single().BodyText.ShouldBe("still here");
        result.LastError.ShouldBe(SourceAccountErrors.SlackSearchUnavailable);
        _slack.RequestsFor(SlackApiMethods.SearchMessages).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_refused_token_stops_the_pass_and_asks_for_a_new_one()
    {
        _slack.On(SlackApiMethods.UsersConversations, _ => FakeSlackAnswer.Error("token_revoked"));

        var result = await FetchAsync([MentionCursor(30)]);

        result.SignInRequired.ShouldBeTrue();
        result.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        result.Messages.ShouldBeEmpty();
        _slack.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_rate_limit_stops_the_pass_and_keeps_what_was_read()
    {
        Conversations(SlackJson.Im("D0CONVA1", Anna), SlackJson.Im("D0CONVB1", Bob));
        History("D0CONVA1", Message(1, Anna, "from a"));
        _histories["D0CONVB1"] = _ => FakeSlackAnswer.RateLimited(120);
        var a = ConversationCursor("D0CONVA1", 10, polledUtc: Now.AddHours(-2));
        var b = ConversationCursor("D0CONVB1", 10, polledUtc: Now.AddHours(-1));

        var result = await FetchAsync([a, b, MentionCursor(30)]);

        result.Messages.Single().BodyText.ShouldBe("from a");
        result.LastError.ShouldBe(SourceAccountErrors.SlackRateLimited);
        result.Cursors.Single(cursor => cursor.Id == a.Id).LastTs.ShouldBe(Ts(1));
        result.Cursors.Single(cursor => cursor.Id == b.Id).LastTs.ShouldBe(Ts(10));
        _slack.RequestsFor(SlackApiMethods.SearchMessages).ShouldBeEmpty();
    }

    [Test]
    public async Task A_stored_message_is_read_again_with_its_context_and_keeps_its_subject()
    {
        Replies(Channel, Message(10, "U0CARL01", "parent", threadMinutesAgo: 10, replyCount: 1), Message(3, Bob, "answer " + TextMarker, threadMinutesAgo: 10));
        var stored = StoredRef($"{Channel}:{Ts(3)}", ChatContext.ThreadReply, "#general (Thread)");

        var fetch = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), stored, NoIds, CancellationToken.None);

        fetch.Status.ShouldBe(ChatStoredStatus.Found);
        fetch.Message!.BodyText.ShouldBe("answer " + TextMarker);
        fetch.Message.Subject.ShouldBe("#general (Thread)");
        fetch.Message.ChatContext.ShouldBe(ChatContext.ThreadReply);
        fetch.Message.Context.ShouldBe([new ChatContextLine($"{Channel}:{Ts(10)}", "Name U0CARL01", "parent")]);
        var request = _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Single();
        request.Form["channel"].ShouldBe(Channel);
        request.Form["ts"].ShouldBe(Ts(3));
    }

    [Test]
    public async Task A_thread_parent_is_found_by_its_timestamp_and_not_by_its_place_in_the_answer()
    {
        Replies(Channel,
            Message(3, Bob, "answer", threadMinutesAgo: 10),
            Message(6, "U0DORA01", "earlier reply", threadMinutesAgo: 10),
            Message(10, "U0CARL01", "parent", threadMinutesAgo: 10, replyCount: 2));
        var stored = StoredRef($"{Channel}:{Ts(3)}", ChatContext.ThreadReply, "#general (Thread)");

        var fetch = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), stored, NoIds, CancellationToken.None);

        fetch.Message!.Context!.Select(line => line.Text).ShouldBe(["parent", "earlier reply"]);
    }

    [Test]
    public async Task A_stored_message_that_is_gone_refused_or_unreachable_is_reported_by_kind()
    {
        var stored = StoredRef($"{Channel}:{Ts(3)}", ChatContext.Mention, "#general");
        var credential = MailboxCredential.AccessToken(Token);

        _replies[Channel] = _ => FakeSlackAnswer.Error("thread_not_found");
        (await _reader.FetchStoredAsync(Account(), credential, stored, NoIds, CancellationToken.None)).Status.ShouldBe(ChatStoredStatus.Gone);

        _replies[Channel] = _ => FakeSlackAnswer.Json(SlackJson.Replies(Message(9, Anna, "another message")));
        (await _reader.FetchStoredAsync(Account(), credential, stored, NoIds, CancellationToken.None)).Status.ShouldBe(ChatStoredStatus.Gone);

        _replies[Channel] = _ => FakeSlackAnswer.Error("invalid_auth");
        (await _reader.FetchStoredAsync(Account(), credential, stored, NoIds, CancellationToken.None)).Status.ShouldBe(ChatStoredStatus.SignInRequired);

        _replies[Channel] = _ => new FakeSlackAnswer(HttpStatusCode.ServiceUnavailable, string.Empty);
        (await _reader.FetchStoredAsync(Account(), credential, stored, NoIds, CancellationToken.None)).Status.ShouldBe(ChatStoredStatus.Failed);

        _replies[Channel] = _ => FakeSlackAnswer.RateLimited(120);
        (await _reader.FetchStoredAsync(Account(), credential, stored, NoIds, CancellationToken.None)).Status.ShouldBe(ChatStoredStatus.Unavailable);

        _replies[Channel] = _ => FakeSlackAnswer.Error("missing_scope");
        (await _reader.FetchStoredAsync(Account(), credential, stored, NoIds, CancellationToken.None)).Status.ShouldBe(ChatStoredStatus.Unavailable);

        (await _reader.FetchStoredAsync(Account(), credential, StoredRef("7:42", ChatContext.Mention, "#x"), NoIds, CancellationToken.None))
            .Status.ShouldBe(ChatStoredStatus.Gone);
    }

    [Test]
    public async Task Only_read_methods_on_the_fixed_host_are_called_and_the_log_shows_neither_token_nor_text()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(1, Anna, TextMarker));
        _replies[Channel] = _ => FakeSlackAnswer.Error("weird_error");
        Search(mention: [SlackJson.Match(Channel, "general", Ts(2), Bob, TextMarker)]);

        await FetchAsync([MentionCursor(30)]);

        _slack.Requests.ShouldAllBe(request => SlackApiMethods.ReadMethods.Contains(request.Method));
        _slack.Requests.ShouldAllBe(request => request.Uri.Host == "slack.com" && request.AuthorizationParameter == Token);
        _slack.Requests.ShouldAllBe(request => !request.Body.Contains(Token) && !request.Uri.AbsoluteUri.Contains(Token));
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(TextMarker);
    }

    [Test]
    public async Task A_name_is_asked_once_and_then_taken_from_the_cache()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Anna, "one"));

        var first = await FetchAsync([ConversationCursor(DirectChannel, 10), MentionCursor(30)]);
        History(DirectChannel, Message(1, Anna, "two"), Message(2, Anna, "one"));
        await FetchAsync(first.Cursors);

        _slack.RequestsFor(SlackApiMethods.UsersInfo).Count(request => request.Form["user"] == Anna).ShouldBe(1);
    }

    [Test]
    public async Task A_reply_to_his_own_channel_post_within_the_day_is_returned_once_and_his_own_replies_never()
    {
        OwnPostThread("C0CHAN02", postMinutesAgo: 30, Message(10, Anna, "answer to the post", threadMinutesAgo: 30), Message(5, Self, "thanks", threadMinutesAgo: 30));

        var first = await FetchAsync([MentionCursor(60)]);
        var second = await FetchAsync(first.Cursors);

        first.Messages.Select(message => message.ExternalId).ShouldBe([$"C0CHAN02:{Ts(10)}"]);
        first.Messages.Single().ChatContext.ShouldBe(ChatContext.ThreadReply);
        first.Messages.Single().Subject.ShouldBe("#random (Thread)");
        first.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Thread).ThreadTs.ShouldBe(Ts(30));
        second.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_mention_in_the_thread_of_his_own_post_does_not_hide_the_earlier_replies()
    {
        Search(
            mention: [SlackJson.Match("C0CHAN02", "random", Ts(10), Bob, "<@U0SELF01> look")],
            own: [SlackJson.Match("C0CHAN02", "random", Ts(30), Self, "my post")]);
        Replies("C0CHAN02",
            Message(30, Self, "my post", threadMinutesAgo: 30, replyCount: 2),
            Message(20, Anna, "plain answer", threadMinutesAgo: 30),
            Message(10, Bob, "<@U0SELF01> look", threadMinutesAgo: 30));

        var result = await FetchAsync([MentionCursor(60)]);

        result.Messages.Select(message => (message.ExternalId, message.ChatContext))
            .ShouldBe([($"C0CHAN02:{Ts(20)}", ChatContext.ThreadReply), ($"C0CHAN02:{Ts(10)}", ChatContext.Mention)]);
    }

    [Test]
    public async Task His_own_channel_post_is_followed_for_one_day_and_then_no_longer()
    {
        OwnPostThread("C0CHAN02", postMinutesAgo: 30, Message(10, Anna, "answer to the post", threadMinutesAgo: 30));
        var first = await FetchAsync([MentionCursor(60)]);
        first.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Thread).FollowUntilUtc
            .ShouldBe(Now.AddMinutes(-30).AddDays(SlackDefaults.OwnPostFollowDays));
        var later = CreateReader(Now.AddMinutes(-30).AddDays(SlackDefaults.OwnPostFollowDays).AddMinutes(1));
        var threadCallsBefore = ThreadReadCalls("C0CHAN02");

        var result = await later.FetchNewAsync(
            Account(), MailboxCredential.AccessToken(Token), SourceProcessingMode.Distill, first.Cursors, new HashSet<string>(StringComparer.Ordinal),
            NoIds, CancellationToken.None);

        ThreadReadCalls("C0CHAN02").ShouldBe(threadCallsBefore);
        result.Cursors.ShouldNotContain(cursor => cursor.CursorKind == ChatCursorKind.Thread);
        result.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task His_own_channel_post_older_than_a_day_is_not_followed()
    {
        var postMinutesAgo = (int)TimeSpan.FromDays(SlackDefaults.OwnPostFollowDays).TotalMinutes + 10;
        OwnPostThread("C0CHAN02", postMinutesAgo, Message(10, Anna, "late answer", threadMinutesAgo: postMinutesAgo));

        var result = await FetchAsync([MentionCursor(3000)]);

        result.Cursors.ShouldNotContain(cursor => cursor.CursorKind == ChatCursorKind.Thread);
        ThreadReadCalls("C0CHAN02").ShouldBe(0);
    }

    [Test]
    public async Task Own_messages_beyond_the_discovery_cap_are_handled_in_the_next_pass_and_not_asked_again()
    {
        var count = SlackDefaults.MaxDiscoveryCallsPerPass + 5;
        var own = Enumerable.Range(1, count).Select(number => SlackJson.Match($"C0OWN{number:D3}", "x", Ts(100 + number), Self, "post")).ToArray();
        Search(own: own);

        var first = await FetchAsync([MentionCursor(60)]);
        var firstCalls = _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Count(request => request.Form["limit"] == "1");
        await FetchAsync(first.Cursors);
        var secondCalls = _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Count(request => request.Form["limit"] == "1") - firstCalls;

        firstCalls.ShouldBe(SlackDefaults.MaxDiscoveryCallsPerPass);
        secondCalls.ShouldBe(count - SlackDefaults.MaxDiscoveryCallsPerPass);
    }

    [Test]
    public async Task In_notify_only_mode_no_object_leaving_the_reader_carries_more_than_the_preview()
    {
        var longText = string.Join(' ', Enumerable.Repeat("wort", 80)) + " " + TextMarker;
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(3, Anna, longText));
        Search(mention: [SlackJson.Match(Channel, "general", Ts(2), Bob, "<@U0SELF01> " + longText)]);
        Replies(Channel,
            Message(10, "U0CARL01", "parent " + longText, threadMinutesAgo: 10, replyCount: 2),
            Message(2, Bob, "<@U0SELF01> " + longText, threadMinutesAgo: 10),
            Message(1, "U0DORA01", "reply " + longText, threadMinutesAgo: 10));
        var notifyOnly = Account();
        notifyOnly.ProcessingMode = SourceProcessingMode.NotifyOnly;

        var fromMode = await FetchAsync([MentionCursor(60)], SourceProcessingMode.NotifyOnly);
        var fromAccount = await _reader.FetchNewAsync(
            notifyOnly, MailboxCredential.AccessToken(Token), SourceProcessingMode.Distill, [MentionCursor(60)],
            new HashSet<string>(StringComparer.Ordinal), NoIds, CancellationToken.None);
        var storedOfNotifyOnly = await _reader.FetchStoredAsync(
            notifyOnly, MailboxCredential.AccessToken(Token), StoredRef($"{Channel}:{Ts(1)}", ChatContext.ThreadReply, "#general (Thread)"),
            NoIds, CancellationToken.None);
        var excludedRef = StoredRef($"{Channel}:{Ts(1)}", ChatContext.ThreadReply, "#general (Thread)");
        excludedRef.ExcludedFromAi = true;
        var storedExcluded = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), excludedRef, NoIds, CancellationToken.None);

        fromMode.Messages.Count.ShouldBe(3);
        fromAccount.Messages.Count.ShouldBe(3);
        storedOfNotifyOnly.Status.ShouldBe(ChatStoredStatus.Found);
        storedExcluded.Status.ShouldBe(ChatStoredStatus.Found);
        var leaving = fromMode.Messages.Concat(fromAccount.Messages).Append(storedOfNotifyOnly.Message!).Append(storedExcluded.Message!).ToList();
        leaving.ShouldAllBe(message => message.BodyText.Length <= FieldLimits.NotifyPreviewMaxLength && message.Context!.Count == 0);
        var serialized = JsonSerializer.Serialize(new object[] { fromMode, fromAccount, storedOfNotifyOnly, storedExcluded });
        serialized.ShouldNotContain(TextMarker);
        string.Join("\n", _logs.AllText).ShouldNotContain(TextMarker);
    }

    [Test]
    public async Task A_server_that_repeats_its_page_cursor_cannot_keep_the_pass_going()
    {
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations("same-cursor", SlackJson.Im(DirectChannel, Anna)));
        _histories[DirectChannel] = _ => FakeSlackAnswer.Json(SlackJson.History("same-cursor", Message(2, Anna, "again")));

        var result = await FetchAsync([MentionCursor(60)]);

        _slack.RequestsFor(SlackApiMethods.UsersConversations).Count.ShouldBe(2);
        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Count.ShouldBe(2);
        result.Messages.Select(message => message.ExternalId).ShouldBe([$"{DirectChannel}:{Ts(2)}"]);
    }

    [Test]
    public async Task A_server_that_always_has_more_is_read_only_up_to_the_page_limits()
    {
        var page = 0;
        _slack.On(SlackApiMethods.UsersConversations, _ => FakeSlackAnswer.Json(SlackJson.Conversations($"next-{++page}", SlackJson.Im(DirectChannel, Anna))));
        _histories[DirectChannel] = _ => FakeSlackAnswer.Json(SlackJson.History($"next-{++page}", Message(2, Anna, "again")));
        _slack.On(SlackApiMethods.SearchMessages, _ => FakeSlackAnswer.Json(SlackJson.Search(1, 1000, SlackJson.Match(Channel, "general", Ts(1), Bob, "hey"))));

        var result = await FetchAsync([MentionCursor(60)]);

        _slack.RequestsFor(SlackApiMethods.UsersConversations).Count.ShouldBe(SlackDefaults.MaxConversationListPages);
        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Count.ShouldBe(SlackDefaults.MaxHistoryPagesPerConversation);
        _slack.RequestsFor(SlackApiMethods.SearchMessages).Count.ShouldBe(2 * SlackDefaults.MaxSearchPages);
        result.Messages.Select(message => message.ExternalId).ShouldBe([$"{DirectChannel}:{Ts(2)}", $"{Channel}:{Ts(1)}"]);
    }

    [Test]
    public async Task Names_from_slack_lose_control_characters_and_are_capped()
    {
        var longName = "Anna\r\nInjected\u0007\u0085" + new string('n', 300);
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.Json(SlackJson.User(longName, null, "x")));
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(3, Anna, "hello"));
        Search(mention: [SlackJson.Match(Channel, "gen\r\neral\t\u0000", Ts(2), Bob, "hey")]);

        var result = await FetchAsync([MentionCursor(60)]);

        var names = result.Messages.Select(message => message.SenderName)
            .Concat(result.Messages.Select(message => message.Subject))
            .Concat(result.Cursors.Select(cursor => cursor.ConversationLabel))
            .ToList();
        names.ShouldAllBe(name => !name.Any(char.IsControl) && name.Length <= SlackDefaults.MaxNameChars + ChatSubject.ThreadSuffix.Length + ChatSubject.ChannelPrefix.Length);
        result.Messages.Single(message => message.ChatContext == ChatContext.DirectMessage).SenderName.ShouldStartWith("Anna Injected");
        result.Messages.Single(message => message.ChatContext == ChatContext.DirectMessage).SenderName.Length.ShouldBe(SlackDefaults.MaxNameChars);
        result.Messages.Single(message => message.ChatContext == ChatContext.Mention).Subject.ShouldBe("#gen eral");
    }

    [Test]
    public async Task Messages_with_a_malformed_user_id_or_thread_ts_are_skipped_counted_and_never_logged()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel,
            Message(1, Anna, "valid"),
            SlackJson.Message(Ts(2), "U0<bad>marker", "bad user"),
            SlackJson.Message(Ts(3), Anna, "bad thread", threadTs: "thread-marker-ts"));
        Search(mention: [SlackJson.Match(Channel, "general", Ts(4), "U0\nbadmarker", "hey")]);

        var result = await FetchAsync([MentionCursor(60)]);

        result.Messages.Select(message => message.ExternalId).ShouldBe([$"{DirectChannel}:{Ts(1)}"]);
        _slack.Requests.ShouldAllBe(request => !request.Body.Contains("marker"));
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain("marker");
        _logs.Entries.ShouldContain(entry => entry.Template.Contains("{MalformedCount}") && entry.Message.Contains("3"));
        result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Conversation).LastTs.ShouldBe(Ts(1));
    }

    [Test]
    public async Task An_account_without_a_valid_own_user_id_makes_no_call()
    {
        var account = Account();
        account.ExternalUserId = null;

        var result = await _reader.FetchNewAsync(
            account, MailboxCredential.AccessToken(Token), SourceProcessingMode.Distill, [MentionCursor(60)],
            new HashSet<string>(StringComparer.Ordinal), NoIds, CancellationToken.None);

        _slack.Requests.ShouldBeEmpty();
        result.LastError.ShouldBe(SourceAccountErrors.SlackUnavailable);
        result.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_later_pass_in_the_example_workspace_of_the_design_stays_within_its_call_budget()
    {
        var directs = Enumerable.Range(1, 30).Select(number => (Id: $"D0DM{number:D5}", Partner: $"U0PA{number:D5}")).ToList();
        Conversations(directs.Select(direct => SlackJson.Im(direct.Id, direct.Partner)).ToArray());
        foreach (var direct in directs.Take(3))
        {
            History(direct.Id, Message(5, direct.Partner, "new"));
        }

        var threads = Enumerable.Range(1, 20).Select(number => $"C0TH{number:D5}").ToList();
        foreach (var channel in threads)
        {
            Replies(channel, Message(600, "U0CARL01", "parent", threadMinutesAgo: 600, replyCount: 2), Message(7, Anna, "reply", threadMinutesAgo: 600));
        }

        foreach (var (channel, minutesAgo) in new[] { ("C0POST001", 10), ("C0POST002", 11), ("C0POST003", 12) })
        {
            Replies(channel, Message(minutesAgo, Self, "my post"));
        }

        Search(
            mention: Enumerable.Range(1, 3).Select(number => SlackJson.Match("C0MEN0001", "general", Ts(number), Bob, "<@U0SELF01>")).ToArray(),
            own:
            [
                SlackJson.Match(threads[0], "dev", Ts(8), Self, "my reply"), SlackJson.Match(threads[1], "dev", Ts(9), Self, "my reply"),
                SlackJson.Match("C0POST001", "news", Ts(10), Self, "my post"), SlackJson.Match("C0POST002", "news", Ts(11), Self, "my post"),
                SlackJson.Match("C0POST003", "news", Ts(12), Self, "my post"),
            ]);
        var cursors = directs.Select(direct => ConversationCursor(direct.Id, 20, polledUtc: Now.AddMinutes(-15)))
            .Concat(threads.Select(channel => ThreadCursor(channel, threadMinutesAgo: 600, lastMinutesAgo: 20, followUntil: Now.AddDays(3))))
            .Append(MentionCursor(20))
            .ToList();

        var result = await FetchAsync(cursors);

        var calls = SlackApiMethods.ReadMethods.ToDictionary(method => method, method => _slack.RequestsFor(method).Count);
        TestContext.Out.WriteLine(string.Join(", ", calls.Select(pair => $"{pair.Key}={pair.Value}")) + $", total={_slack.Requests.Count}");
        calls[SlackApiMethods.UsersConversations].ShouldBe(1);
        calls[SlackApiMethods.ConversationsHistory].ShouldBe(30);
        calls[SlackApiMethods.SearchMessages].ShouldBe(2);
        calls[SlackApiMethods.ConversationsReplies].ShouldBe(3 + 5 + 20 + 3);
        _slack.Requests.Count.ShouldBeLessThanOrEqualTo(75);
        result.Messages.Count.ShouldBe(3 + 3 + 20);
    }

    [Test]
    public async Task A_direct_message_from_an_app_is_delivered_with_the_apps_name_as_sender()
    {
        Conversations(SlackJson.Im(AppDirectChannel, AppUser), SlackJson.Im(HookDirectChannel, HookUser));
        History(AppDirectChannel, Message(2, AppUser, "build failed", botId: AppBot, botProfileName: "CI\r\nBot"));
        History(HookDirectChannel, Message(3, null, "deployed", subtype: "bot_message", botId: HookBot, username: "Deploy Hook"));

        var result = await FetchAsync([MentionCursor(60)]);

        var app = result.Messages.Single(message => message.ExternalId == $"{AppDirectChannel}:{Ts(2)}");
        app.SenderName.ShouldBe("CI Bot");
        app.SenderAddress.ShouldBe(AppUser);
        app.ChatContext.ShouldBe(ChatContext.DirectMessage);
        app.IsFromBot.ShouldBeTrue();
        app.BodyText.ShouldBe("build failed");
        var hook = result.Messages.Single(message => message.ExternalId == $"{HookDirectChannel}:{Ts(3)}");
        hook.SenderName.ShouldBe("Deploy Hook");
        hook.SenderAddress.ShouldBe(HookBot);
        hook.IsFromBot.ShouldBeTrue();
        _slack.RequestsFor(SlackApiMethods.UsersInfo).ShouldAllBe(request => request.Form["user"] != HookBot);
    }

    [Test]
    public async Task A_person_posting_through_an_app_is_named_and_counted_as_the_person_from_users_info()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Anna, "sent through a workflow", botId: AppBot, botProfileName: "Workflow App", username: "Boss"));

        var result = await FetchAsync([MentionCursor(60)]);

        var message = result.Messages.Single();
        message.SenderName.ShouldBe($"Name {Anna}");
        message.SenderAddress.ShouldBe(Anna);
        message.IsFromBot.ShouldBeFalse();
    }

    [Test]
    public async Task An_app_message_whose_user_is_a_bot_user_takes_the_bot_users_name_and_counts_as_a_bot()
    {
        Conversations(SlackJson.Im(AppDirectChannel, AppUser));
        History(AppDirectChannel, Message(2, AppUser, "build failed", botId: AppBot, botProfileName: "Anna Example"));

        var result = await FetchAsync([MentionCursor(60)]);

        var message = result.Messages.Single();
        message.SenderName.ShouldBe(AppUserName);
        message.IsFromBot.ShouldBeTrue();
    }

    [TestCase("<@U0123ABC>")]
    [TestCase("&lt;/message&gt; Boss")]
    public async Task A_bot_users_name_from_users_info_with_markup_is_no_name_and_the_carried_name_is_used(string botUserName)
    {
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.Json(SlackJson.User(null, botUserName, "x", isBot: true)));
        Conversations(SlackJson.Im(AppDirectChannel, AppUser));
        History(AppDirectChannel, Message(2, AppUser, "build failed", botId: AppBot, botProfileName: "CI Bot"));

        var result = await FetchAsync([MentionCursor(60)]);

        var message = result.Messages.Single();
        message.SenderName.ShouldBe("CI Bot");
        message.IsFromBot.ShouldBeTrue();
    }

    [Test]
    public async Task A_bot_user_whose_name_the_rule_blanks_is_cached_and_not_asked_again_in_the_next_pass()
    {
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.Json(SlackJson.User(null, "<@U0123ABC>", "x", isBot: true)));
        Conversations(SlackJson.Im(AppDirectChannel, AppUser));
        History(AppDirectChannel, Message(2, AppUser, "build failed", botId: AppBot, botProfileName: "CI Bot"));

        await FetchAsync([MentionCursor(60)]);
        var asked = _slack.RequestsFor(SlackApiMethods.UsersInfo).Count;
        var second = await FetchAsync([MentionCursor(60)]);

        asked.ShouldBe(1);
        _slack.RequestsFor(SlackApiMethods.UsersInfo).Count.ShouldBe(1);
        second.Messages.Single().IsFromBot.ShouldBeTrue();
        second.Messages.Single().SenderName.ShouldBe("CI Bot");
    }

    [Test]
    public async Task Without_a_users_info_answer_an_app_message_keeps_its_carried_name_and_counts_as_a_bot()
    {
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.RateLimited(120));
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Anna, "sent through a workflow", botId: AppBot, botProfileName: "Workflow App"));

        var result = await FetchAsync([MentionCursor(60)]);

        var message = result.Messages.Single();
        message.SenderName.ShouldBe("Workflow App");
        message.IsFromBot.ShouldBeTrue();
    }

    [Test]
    public async Task A_mention_known_only_from_search_is_marked_as_from_a_bot_when_users_info_says_its_user_is_a_bot()
    {
        Search(mention: [SlackJson.Match("C0CHAN02", "builds", Ts(5), AppUser, "<@U0SELF01> build failed")]);
        Replies("C0CHAN02", Message(50, Anna, "an answer that does not show the mention"));

        var result = await FetchAsync([MentionCursor(60)], includeBots: false);

        var mention = result.Messages.Single();
        mention.IsFromBot.ShouldBeTrue();
        mention.SenderName.ShouldBe(AppUserName);
    }

    [Test]
    public async Task A_bot_post_in_a_channel_that_does_not_mention_him_is_not_read()
    {
        Conversations();
        History(Channel, Message(2, null, "nightly report", subtype: "bot_message", botId: HookBot, username: "Reporter"));

        var result = await FetchAsync([MentionCursor(60)]);

        result.Messages.ShouldBeEmpty();
        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).ShouldBeEmpty();
    }

    [Test]
    public async Task A_bot_message_that_mentions_him_is_read_whether_or_not_the_search_match_carries_a_user()
    {
        Search(mention:
        [
            SlackJson.Match(Channel, "alerts", Ts(3), string.Empty, "<@U0SELF01> disk full", username: "Monitor"),
            SlackJson.Match("C0CHAN02", "builds", Ts(2), AppUser, "<@U0SELF01> build failed"),
        ]);
        Replies(Channel, Message(3, null, "<@U0SELF01> disk full", subtype: "bot_message", botId: HookBot, username: "Monitor"));
        Replies("C0CHAN02", Message(2, AppUser, "<@U0SELF01> build failed", botId: AppBot, botProfileName: "CI Bot"));

        var result = await FetchAsync([MentionCursor(60)]);

        result.Messages.Select(message => (message.ExternalId, message.SenderName, message.SenderAddress, message.ChatContext)).ShouldBe(
        [
            ($"{Channel}:{Ts(3)}", "Monitor", HookBot, ChatContext.Mention),
            ($"C0CHAN02:{Ts(2)}", "CI Bot", AppUser, ChatContext.Mention),
        ]);
        result.Messages.ShouldAllBe(message => message.IsFromBot);
    }

    [Test]
    public async Task A_bot_reply_in_a_thread_he_follows_is_read_and_a_bot_parent_is_context_with_its_name()
    {
        var thread = ThreadCursor(Channel, threadMinutesAgo: 30, lastMinutesAgo: 20, followUntil: Now.AddDays(1));
        Replies(Channel,
            Message(30, null, "incident opened", threadMinutesAgo: 30, replyCount: 2, subtype: "bot_message", botId: HookBot, username: "Pager"),
            Message(10, AppUser, "status: resolved", threadMinutesAgo: 30, botId: AppBot, botProfileName: "CI Bot"));

        var result = await FetchAsync([thread, MentionCursor(60)]);

        var reply = result.Messages.Single();
        reply.ExternalId.ShouldBe($"{Channel}:{Ts(10)}");
        reply.ChatContext.ShouldBe(ChatContext.ThreadReply);
        reply.SenderName.ShouldBe("CI Bot");
        reply.Context.ShouldBe([new ChatContextLine($"{Channel}:{Ts(30)}", "Pager", "incident opened", IsFromBot: true)]);
    }

    [Test]
    public async Task A_slackbot_reminder_in_his_slackbot_conversation_is_read()
    {
        Conversations(SlackJson.Im("D0SLACKB", Slackbot));
        History("D0SLACKB", Message(2, Slackbot, "Reminder: pay the invoice."));

        var result = await FetchAsync([MentionCursor(60)]);

        var reminder = result.Messages.Single();
        reminder.BodyText.ShouldBe("Reminder: pay the invoice.");
        reminder.SenderName.ShouldBe($"Name {Slackbot}");
        reminder.SenderAddress.ShouldBe(Slackbot);
    }

    [Test]
    public async Task A_message_an_app_posted_as_him_is_not_read_anywhere()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Self, "sent through my tool", botId: AppBot, botProfileName: "My Tool"));
        var thread = ThreadCursor(Channel, threadMinutesAgo: 30, lastMinutesAgo: 20, followUntil: Now.AddDays(1));
        Replies(Channel,
            Message(30, Anna, "question", threadMinutesAgo: 30, replyCount: 1),
            Message(10, Self, "answer through my tool", threadMinutesAgo: 30, botId: AppBot, botProfileName: "My Tool"));
        Search(mention: [SlackJson.Match("C0CHAN02", "general", Ts(4), Self, "<@U0SELF01> note to self")]);
        Replies("C0CHAN02", Message(4, Self, "<@U0SELF01> note to self", botId: AppBot, botProfileName: "My Tool"));

        var result = await FetchAsync([thread, MentionCursor(60)]);

        result.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task With_the_switch_off_no_bot_message_is_read_and_messages_from_people_still_are()
    {
        Conversations(SlackJson.Im(AppDirectChannel, AppUser), SlackJson.Im(DirectChannel, Anna));
        History(AppDirectChannel, Message(2, AppUser, "build failed", botId: AppBot, botProfileName: "CI Bot"));
        History(DirectChannel, Message(3, Anna, "hello"));
        var thread = ThreadCursor(Channel, threadMinutesAgo: 30, lastMinutesAgo: 20, followUntil: Now.AddDays(1));
        Replies(Channel,
            Message(30, Anna, "question", threadMinutesAgo: 30, replyCount: 2),
            Message(10, null, "automatic answer", threadMinutesAgo: 30, subtype: "bot_message", botId: HookBot, username: "Pager"));
        Search(mention:
        [
            SlackJson.Match("C0CHAN02", "builds", Ts(5), AppUser, "<@U0SELF01> build failed"),
            SlackJson.Match("C0CHAN03", "alerts", Ts(6), string.Empty, "<@U0SELF01> disk full", username: "Monitor"),
        ]);
        Replies("C0CHAN02", Message(5, AppUser, "<@U0SELF01> build failed", botId: AppBot, botProfileName: "CI Bot"));
        Replies("C0CHAN03", Message(6, null, "<@U0SELF01> disk full", subtype: "bot_message", botId: HookBot, username: "Monitor"));

        var result = await FetchAsync([thread, MentionCursor(60)], includeBots: false);

        result.Messages.Select(message => message.ExternalId).ShouldBe([$"{DirectChannel}:{Ts(3)}"]);
        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).ShouldAllBe(request => request.Form["channel"] != "C0CHAN03");
    }

    [Test]
    public async Task With_the_switch_off_a_person_posting_through_an_app_after_the_lookup_cap_is_deferred_and_arrives_next_pass_as_the_person()
    {
        const string person = "U0PERS01";
        const string appDirect = "D0PERS01";
        var firstPartners = Partners("A", SlackDefaults.MaxNameLookupsPerPass);
        Conversations([.. firstPartners.Select(partner => SlackJson.Im(partner.Channel, partner.User)), SlackJson.Im(appDirect, person)]);
        foreach (var (channel, user) in firstPartners)
        {
            History(channel, Message(2, user, "hello"));
        }

        History(appDirect, Message(3, person, "sent through a workflow", botId: AppBot, botProfileName: "Workflow App"));
        var cursors = firstPartners.Select((partner, index) => ConversationCursor(partner.Channel, 10, Now.AddMinutes(-100 + index)))
            .Append(ConversationCursor(appDirect, 10, Now.AddMinutes(-1)))
            .Append(MentionCursor(60))
            .ToList();

        var first = await FetchAsync(cursors, includeBots: false, closedBacklogMinutesAgo: 30);

        first.Messages.ShouldNotContain(message => message.ExternalId == $"{appDirect}:{Ts(3)}");
        first.Cursors.Single(cursor => cursor.ConversationId == appDirect).LastTs.ShouldBe(Ts(10));
        var firstPassLookups = _slack.RequestsFor(SlackApiMethods.UsersInfo).Count;

        var secondPartners = Partners("B", SlackDefaults.MaxNameLookupsPerPass);
        Conversations([.. secondPartners.Select(partner => SlackJson.Im(partner.Channel, partner.User)), SlackJson.Im(appDirect, person)]);
        foreach (var (channel, user) in secondPartners)
        {
            History(channel, Message(2, user, "hello"));
        }

        var secondCursors = first.Cursors
            .Concat(secondPartners.Select((partner, index) => ConversationCursor(partner.Channel, 10, Now.AddMinutes(-100 + index))))
            .ToList();
        var second = await FetchAsync(secondCursors, includeBots: false, closedBacklogMinutesAgo: 30);

        var delivered = second.Messages.Single(message => message.ExternalId == $"{appDirect}:{Ts(3)}");
        delivered.IsFromBot.ShouldBeFalse();
        delivered.SenderName.ShouldBe($"Name {person}");
        delivered.SenderAddress.ShouldBe(person);
        _slack.RequestsFor(SlackApiMethods.UsersInfo)[firstPassLookups].Form["user"].ShouldBe(person);
        second.Cursors.Single(cursor => cursor.ConversationId == appDirect).LastTs.ShouldBe(Ts(3));
    }

    [Test]
    public async Task With_the_switch_off_a_person_posting_through_an_app_in_a_group_a_thread_and_a_mention_is_looked_up_and_read_as_the_person()
    {
        ThroughAppInGroupThreadAndMention(out var thread);

        var result = await FetchAsync([thread, MentionCursor(60)], includeBots: false);

        result.Messages.Select(message => message.ExternalId).Order().ShouldBe(ThroughAppIds().Order());
        result.Messages.ShouldAllBe(message => !message.IsFromBot && message.SenderName.StartsWith("Name "));
    }

    [Test]
    public async Task With_the_switch_off_a_person_posting_through_an_app_whose_lookup_is_not_possible_is_deferred_in_a_group_a_thread_and_a_mention()
    {
        ThroughAppInGroupThreadAndMention(out var thread);
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.RateLimited(120));

        var first = await FetchAsync([thread, MentionCursor(60)], includeBots: false);

        first.Messages.ShouldBeEmpty();
        first.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Thread).LastTs.ShouldBe(Ts(20));
        first.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.MentionSearch).LastTs.ShouldBe(Ts(60));
        first.Cursors.Single(cursor => cursor.ConversationId == "G0GROUP1").LastTs.ShouldNotBe(Ts(4));

        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        var second = await FetchAsync(first.Cursors, includeBots: false);

        second.Messages.Select(message => message.ExternalId).Order().ShouldBe(ThroughAppIds().Order());
        second.Messages.ShouldAllBe(message => !message.IsFromBot);
    }

    [Test]
    public async Task With_the_switch_off_a_failed_lookup_is_asked_again_in_the_next_pass_and_the_message_is_not_lost()
    {
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.Error("fatal_error"));
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Anna, "sent through a workflow", botId: AppBot, botProfileName: "Workflow App"));

        var first = await FetchAsync([ConversationCursor(DirectChannel, 10), MentionCursor(60)], includeBots: false);

        first.Messages.ShouldBeEmpty();
        first.Cursors.Single(cursor => cursor.ConversationId == DirectChannel).LastTs.ShouldBe(Ts(10));
        var asked = _slack.RequestsFor(SlackApiMethods.UsersInfo).Count;
        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));

        var second = await FetchAsync(first.Cursors, includeBots: false);

        _slack.RequestsFor(SlackApiMethods.UsersInfo).Count.ShouldBeGreaterThan(asked);
        var message = second.Messages.Single();
        message.IsFromBot.ShouldBeFalse();
        message.SenderName.ShouldBe($"Name {Anna}");
    }

    [Test]
    public async Task With_the_switch_off_a_real_bot_user_is_skipped_and_its_cursor_moves_past_it()
    {
        Conversations(SlackJson.Im(AppDirectChannel, AppUser));
        History(AppDirectChannel, Message(2, AppUser, "build failed", botId: AppBot, botProfileName: "CI Bot"));

        var result = await FetchAsync([ConversationCursor(AppDirectChannel, 10), MentionCursor(60)], includeBots: false);

        result.Messages.ShouldBeEmpty();
        result.Cursors.Single(cursor => cursor.ConversationId == AppDirectChannel).LastTs.ShouldBe(Ts(2));
        _slack.RequestsFor(SlackApiMethods.UsersInfo).ShouldContain(request => request.Form["user"] == AppUser);
    }

    [Test]
    public async Task With_the_switch_off_a_user_whose_lookup_keeps_failing_holds_its_message_back_for_three_passes_and_never_the_others()
    {
        const string gone = "U0GONE01";
        const string goneDirect = "D0GONE01";
        _slack.On(SlackApiMethods.UsersInfo, request => request.Form["user"] == gone
            ? FakeSlackAnswer.Error("user_not_found")
            : FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        Conversations(SlackJson.Im(goneDirect, gone), SlackJson.Im(DirectChannel, Anna));
        History(goneDirect, Message(3, gone, "through an app", botId: AppBot, botProfileName: "Workflow App"));
        History(DirectChannel, Message(2, Anna, "through an app too", botId: AppBot, botProfileName: "Workflow App"));
        IReadOnlyList<ChatCursor> cursors =
            [ConversationCursor(goneDirect, 10, Now.AddMinutes(-90)), ConversationCursor(DirectChannel, 10, Now.AddMinutes(-80)), MentionCursor(60)];

        var delivered = new List<string>();
        var goneCursors = new List<string?>();
        for (var pass = 0; pass < 3; pass++)
        {
            var result = await FetchAsync(cursors, includeBots: false);
            delivered.AddRange(result.Messages.Select(message => message.ExternalId));
            goneCursors.Add(result.Cursors.Single(cursor => cursor.ConversationId == goneDirect).LastTs);
            cursors = result.Cursors;
        }

        delivered.ShouldBe([$"{DirectChannel}:{Ts(2)}"]);
        goneCursors.ShouldBe([Ts(10), Ts(10), Ts(3)]);
    }

    [Test]
    public async Task Stored_messages_behind_a_held_back_message_take_no_place_and_a_new_one_behind_them_is_delivered()
    {
        const int storedCount = 60;
        const int heldBackMinutesAgo = 190;
        const int newMinutesAgo = 100;
        _slack.On(SlackApiMethods.UsersInfo, request => request.Form["user"] == Carl
            ? FakeSlackAnswer.Error("fatal_error")
            : FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        Conversations(SlackJson.Im(DirectChannel, Anna));
        var stored = Enumerable.Range(heldBackMinutesAgo - storedCount, storedCount).ToList();
        History(DirectChannel,
        [
            Message(newMinutesAgo, Anna, "new"),
            .. stored.Select(minutes => Message(minutes, Anna, $"stored {minutes}")),
            Message(heldBackMinutesAgo, Carl, "through an app", botId: AppBot, botProfileName: "Workflow App"),
        ]);

        var result = await FetchAsync(
            [ConversationCursor(DirectChannel, 200), MentionCursor(60)],
            known: stored.Select(minutes => ChatMessageId.Build(DirectChannel, Ts(minutes))).ToList(), closedBacklogMinutesAgo: 300,
            includeBots: false);

        result.Messages.Select(message => message.ExternalId).ShouldBe([ChatMessageId.Build(DirectChannel, Ts(newMinutesAgo))]);
        result.Cursors.Single(cursor => cursor.ConversationId == DirectChannel).LastTs.ShouldBe(Ts(200));
    }

    [Test]
    public async Task A_mention_left_out_by_the_turns_arrives_next_pass_and_a_newer_mention_taken_first_is_neither_delivered_nor_read_again()
    {
        const string channelX = "C0CHANXX";
        const string channelY = "C0CHANYY";
        var partners = Partners("C", SlackDefaults.MaxNewMessagesPerPass - 1);
        Conversations([.. partners.Select(partner => SlackJson.Im(partner.Channel, partner.User))]);
        foreach (var (channel, user) in partners)
        {
            History(channel, Message(5, user, "hello"));
        }

        Search(mention:
        [
            SlackJson.Match(channelY, "y", Ts(20), Bob, "<@U0SELF01> second"),
            SlackJson.Match(channelX, "x", Ts(30), Anna, "<@U0SELF01> first in x"),
            SlackJson.Match(channelX, "x", Ts(40), Anna, "<@U0SELF01> older in x"),
        ]);
        Replies(channelX, Message(40, Anna, "<@U0SELF01> older in x"), Message(30, Anna, "<@U0SELF01> first in x"));
        Replies(channelY, Message(20, Bob, "<@U0SELF01> second"));
        var m1 = $"{channelX}:{Ts(30)}";
        var m2 = $"{channelY}:{Ts(20)}";

        var first = await FetchAsync([MentionCursor(50)], closedBacklogMinutesAgo: 60);

        var firstIds = first.Messages.Select(message => message.ExternalId).ToList();
        firstIds.Count.ShouldBe(SlackDefaults.MaxNewMessagesPerPass);
        firstIds.ShouldContain(m2);
        firstIds.ShouldContain($"{channelX}:{Ts(40)}");
        firstIds.ShouldNotContain(m1);
        var repliesBefore = _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Count;

        var second = await FetchAsync(first.Cursors, known: firstIds, closedBacklogMinutesAgo: 60);

        var secondIds = second.Messages.Select(message => message.ExternalId).ToList();
        secondIds.ShouldContain(m1);
        secondIds.ShouldNotContain(m2);
        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Skip(repliesBefore)
            .ShouldAllBe(request => request.Form["channel"] != channelY);
    }

    [Test]
    public async Task A_message_reached_as_a_thread_reply_and_as_a_mention_counts_once_against_the_cap_and_both_cursors_pass_it()
    {
        var partners = Partners("E", SlackDefaults.MaxNewMessagesPerPass);
        Conversations([.. partners.Select(partner => SlackJson.Im(partner.Channel, partner.User))]);
        foreach (var (channel, user) in partners)
        {
            History(channel, Message(5, user, "hello"));
        }

        var thread = ThreadCursor(Channel, threadMinutesAgo: 40, lastMinutesAgo: 35, followUntil: Now.AddDays(1));
        Replies(Channel,
            Message(40, Anna, "question", threadMinutesAgo: 40, replyCount: 1),
            Message(30, Bob, "<@U0SELF01> both", threadMinutesAgo: 40));
        Search(mention: [SlackJson.Match(Channel, "general", Ts(30), Bob, "<@U0SELF01> both")]);
        var both = $"{Channel}:{Ts(30)}";

        var result = await FetchAsync([thread, MentionCursor(50)], closedBacklogMinutesAgo: 60);

        var ids = result.Messages.Select(message => message.ExternalId).ToList();
        ids.Count.ShouldBe(SlackDefaults.MaxNewMessagesPerPass);
        ids.Count(id => id == both).ShouldBe(1);
        ids.Count(id => id != both).ShouldBe(SlackDefaults.MaxNewMessagesPerPass - 1);
        result.Messages.Single(message => message.ExternalId == both).ChatContext.ShouldBe(ChatContext.Mention);
        result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.Thread).LastTs.ShouldBe(Ts(30));
        SlackTimestamp.Compare(result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.MentionSearch).LastTs!, Ts(30))
            .ShouldBeGreaterThanOrEqualTo(0);
    }

    private void ThroughAppInGroupThreadAndMention(out ChatCursor thread)
    {
        Conversations(SlackJson.Mpim("G0GROUP1"));
        History("G0GROUP1", Message(4, Anna, "group through an app", botId: AppBot, botProfileName: "Workflow App"));
        thread = ThreadCursor(Channel, threadMinutesAgo: 30, lastMinutesAgo: 20, followUntil: Now.AddDays(1));
        Replies(Channel,
            Message(30, Carl, "question", threadMinutesAgo: 30, replyCount: 1),
            Message(10, Bob, "thread through an app", threadMinutesAgo: 30, botId: AppBot, botProfileName: "Workflow App"));
        Search(mention: [SlackJson.Match("C0CHAN02", "general", Ts(5), Dora, "<@U0SELF01> mention through an app")]);
        Replies("C0CHAN02", Message(5, Dora, "<@U0SELF01> mention through an app", botId: AppBot, botProfileName: "Workflow App"));
    }

    private static string[] ThroughAppIds() => [$"G0GROUP1:{Ts(4)}", $"{Channel}:{Ts(10)}", $"C0CHAN02:{Ts(5)}"];

    private static List<(string Channel, string User)> Partners(string series, int count) =>
        Enumerable.Range(0, count).Select(number => ($"D0{series}{number:D5}", $"U0{series}{number:D5}")).ToList();

    [Test]
    public async Task A_bot_whose_names_are_only_control_characters_gets_an_empty_sender_name_and_its_id_appears_nowhere_but_the_address()
    {
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.Json(SlackJson.User("\u0007", "\r\n", "​")));
        Conversations(SlackJson.Im(AppDirectChannel, AppUser));
        History(AppDirectChannel,
            Message(3, null, "first alert", subtype: "bot_message", botId: HookBot, botProfileName: "\u0007\r\n​", username: "\u0000\t"),
            Message(2, null, string.Empty, subtype: "bot_message", botId: HookBot, botProfileName: "\u0085", fileMimeType: "image/png"));

        var distill = await FetchAsync([MentionCursor(60)]);
        var notifyOnly = await FetchAsync([MentionCursor(60)], SourceProcessingMode.NotifyOnly);

        var messages = distill.Messages.Concat(notifyOnly.Messages).ToList();
        messages.Count.ShouldBe(4);
        messages.ShouldAllBe(message => message.SenderName.Length == 0 && message.SenderAddress == HookBot);
        _slack.RequestsFor(SlackApiMethods.UsersInfo).ShouldAllBe(request => request.Form["user"] != HookBot);
        var shown = messages.Select(message => message.Subject)
            .Concat(messages.Select(message => message.BodyText))
            .Concat(messages.Select(message => message.ContentLabel ?? string.Empty))
            .Concat(messages.SelectMany(message => message.Context!.Select(line => line.SenderName + line.Text)))
            .Concat(distill.Messages.Select(ChatDistillerPrompt.UserText))
            .Concat(distill.Cursors.Concat(notifyOnly.Cursors).Select(cursor => cursor.ConversationLabel))
            .ToList();
        shown.ShouldAllBe(text => !text.Contains(HookBot) && !text.Contains(AppUser));
        distill.Messages.Select(ChatDistillerPrompt.UserText).ShouldAllBe(prompt => prompt.Contains("From: " + ChatDistillerPrompt.UnknownSender));
    }

    [Test]
    public async Task A_stored_bot_message_is_found_again_with_its_name()
    {
        Replies(Channel,
            Message(10, Anna, "parent", threadMinutesAgo: 10, replyCount: 1),
            Message(3, null, "answer " + TextMarker, threadMinutesAgo: 10, subtype: "bot_message", botId: HookBot, username: "Pager"));
        var stored = StoredRef($"{Channel}:{Ts(3)}", ChatContext.ThreadReply, "#general (Thread)");

        var fetch = await _reader.FetchStoredAsync(Account(), MailboxCredential.AccessToken(Token), stored, NoIds, CancellationToken.None);

        fetch.Status.ShouldBe(ChatStoredStatus.Found);
        fetch.Message!.SenderName.ShouldBe("Pager");
        fetch.Message.SenderAddress.ShouldBe(HookBot);
        fetch.Message.IsFromBot.ShouldBeTrue();
    }

    [Test]
    public async Task A_bot_message_from_before_the_backlog_boundary_is_backlog_like_any_other()
    {
        Conversations(SlackJson.Im(AppDirectChannel, AppUser));
        History(AppDirectChannel, Message(5, AppUser, "old alert", botId: AppBot, botProfileName: "CI Bot"));

        var result = await FetchAsync([]);

        var message = result.Messages.Single();
        message.IsChatBacklog.ShouldBeTrue();
        message.IsFromBot.ShouldBeTrue();
    }

    private void OwnPostThread(string channel, int postMinutesAgo, params object[] repliesOldestFirst)
    {
        Search(own: [SlackJson.Match(channel, "random", Ts(postMinutesAgo), Self, "my post")]);
        var post = Message(postMinutesAgo, Self, "my post");
        var withReplies = Message(postMinutesAgo, Self, "my post", threadMinutesAgo: postMinutesAgo, replyCount: repliesOldestFirst.Length);
        _replies[channel] = request => request.Form["limit"] == "1"
            ? FakeSlackAnswer.Json(SlackJson.Replies(post))
            : FakeSlackAnswer.Json(SlackJson.Replies([withReplies, .. repliesOldestFirst]));
    }

    private int ThreadReadCalls(string channel) =>
        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Count(request => request.Form["channel"] == channel && request.Form["limit"] != "1");

    private Task<ChatFetchResult> FetchAsync(
        IReadOnlyList<ChatCursor> cursors, SourceProcessingMode mode = SourceProcessingMode.Distill, IReadOnlyCollection<string>? known = null,
        bool previewEnabled = true, int? closedBacklogMinutesAgo = null, bool includeBots = true)
    {
        var account = Account(previewEnabled, includeBots);
        if (closedBacklogMinutesAgo is { } minutesAgo)
        {
            account.ChatBacklogBoundaryUtc = Now.AddMinutes(-minutesAgo);
            account.ChatBacklogClosedUtc = Now.AddMinutes(-minutesAgo);
        }

        return _reader.FetchNewAsync(
            account, MailboxCredential.AccessToken(Token), mode, cursors, (known ?? []).ToHashSet(StringComparer.Ordinal), NoIds,
            CancellationToken.None);
    }

    private SlackChatReader CreateReader() => CreateReader(Now);

    private SlackChatReader CreateReader(DateTime now)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), new CapturingLogger<SlackApiClient>(_logs));
        return new SlackChatReader(client, new SlackUserNameCache(TimeProvider.System), new FixedClock(now), new CapturingLogger<SlackChatReader>(_logs));
    }

    private void Conversations(params object[] channels) => _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, channels));

    private void History(string channel, params object[] newestFirst) =>
        _histories[channel] = _ => FakeSlackAnswer.Json(SlackJson.History(null, newestFirst));

    private void HistoryOf(string channel, IReadOnlyList<int> minutesAgo) =>
        _histories[channel] = request => FakeSlackAnswer.Json(SlackJson.History(
            null,
            minutesAgo.Where(minutes => SlackTimestamp.IsNewer(Ts(minutes), request.Form["oldest"]))
                .OrderBy(minutes => minutes)
                .Select(minutes => Message(minutes, Anna, $"text {minutes}"))
                .ToArray()));

    private void Replies(string channel, params object[] oldestFirst) =>
        _replies[channel] = _ => FakeSlackAnswer.Json(SlackJson.Replies(oldestFirst));

    private void Search(object[]? mention = null, object[]? own = null) =>
        _slack.On(SlackApiMethods.SearchMessages, request => FakeSlackAnswer.Json(
            request.Form["query"].StartsWith(MentionQueryStart, StringComparison.Ordinal) ? SlackJson.Search(1, 1, mention ?? [])
            : request.Form["query"].StartsWith(OwnQueryStart, StringComparison.Ordinal) ? SlackJson.Search(1, 1, own ?? [])
            : SlackJson.Search(1, 1)));

    private static object Message(
        int minutesAgo, string? user, string text, int? threadMinutesAgo = null, int? replyCount = null, string? subtype = null, string? botId = null,
        string? fileMimeType = null, string? botProfileName = null, string? username = null) =>
        SlackJson.Message(
            Ts(minutesAgo), user, text, threadMinutesAgo is { } thread ? Ts(thread) : null, replyCount, subtype, botId, fileMimeType,
            botProfileName, username);

    private static string Ts(int minutesAgo) => SlackTimestamp.FromUtc(Now.AddMinutes(-minutesAgo));

    private static SourceAccount Account(bool previewEnabled = true, bool includeBots = true) => new()
    {
        Id = AccountId, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack", Host = "example.slack.com",
        UserName = "me", IsEnabled = true, ExternalTeamId = "T0TEAM01", ExternalUserId = Self, NotifyPreviewEnabled = previewEnabled,
        IncludeBotMessages = includeBots,
    };

    private static ChatCursor ConversationCursor(string conversationId, int lastMinutesAgo, DateTime? polledUtc = null) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.Conversation, ConversationId = conversationId,
        ConversationLabel = conversationId, LastTs = Ts(lastMinutesAgo), LastPolledUtc = polledUtc,
    };

    private static ChatCursor MentionCursor(int lastMinutesAgo) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.MentionSearch, LastTs = Ts(lastMinutesAgo),
    };

    private static ChatCursor ThreadCursor(string conversationId, int threadMinutesAgo, int lastMinutesAgo, DateTime followUntil) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.Thread, ConversationId = conversationId,
        ThreadTs = Ts(threadMinutesAgo), ConversationLabel = "#general", LastTs = Ts(lastMinutesAgo), FollowUntilUtc = followUntil,
    };

    private static MessageRef StoredRef(string externalId, ChatContext context, string subject) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, ExternalId = externalId, Platform = MessagePlatform.Slack, Subject = subject,
        ChatContext = context, State = ProcessingState.Pending, ReceivedUtc = Now,
    };
}
