// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Feature F37 against the fake Slack: the read state from <c>conversations.info</c> (direct and group conversations only, never a
/// thread reply or a channel, capped per pass), the answered flag from the owner's own messages the pass sees, and the recheck on the
/// owner's return. Times are minutes before a fixed now.
/// </summary>
[TestFixture]
public class SlackReadStateTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string DirectChannel = "D0CONV01";
    private const string Channel = "C0CHAN01";
    private const string OwnQueryStart = "from:";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly IReadOnlySet<string> NoIds = new HashSet<string>(StringComparer.Ordinal);

    private readonly Dictionary<string, Func<FakeSlackRequest, FakeSlackAnswer>> _histories = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<FakeSlackRequest, FakeSlackAnswer>> _replies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<FakeSlackRequest, FakeSlackAnswer>> _infos = new(StringComparer.Ordinal);

    private FakeSlackHttpHandler _slack = null!;
    private LogCapture _logs = null!;
    private SlackChatReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _histories.Clear();
        _replies.Clear();
        _infos.Clear();
        _slack = new FakeSlackHttpHandler();
        _logs = new LogCapture();
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null));
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1));
        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        _slack.On(SlackApiMethods.ConversationsHistory, request =>
            _histories.TryGetValue(request.Form["channel"], out var answer) ? answer(request) : FakeSlackAnswer.Json(SlackJson.History(null)));
        _slack.On(SlackApiMethods.ConversationsReplies, request =>
            _replies.TryGetValue(request.Form["channel"], out var answer) ? answer(request) : FakeSlackAnswer.Json(SlackJson.Replies()));
        _slack.On(SlackApiMethods.ConversationsInfo, request =>
            _infos.TryGetValue(request.Form["channel"], out var answer) ? answer(request) : FakeSlackAnswer.Error("channel_not_found"));
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), new CapturingLogger<SlackApiClient>(_logs));
        _reader = new SlackChatReader(
            client, new SlackUserNameCache(TimeProvider.System), new FixedClock(Now), new CapturingLogger<SlackChatReader>(_logs));
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task Conversations_info_marks_direct_notes_at_or_before_last_read_as_read_and_later_ones_as_unread()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        Info(DirectChannel, Ts(10));
        var older = Direct(DirectChannel, 20);
        var exact = Direct(DirectChannel, 10);
        var newer = Direct(DirectChannel, 5);

        var result = await FetchAsync([older, exact, newer]);

        var states = result.ReadStates!.ReadStates;
        states[older.ExternalId].ShouldBe(SourceReadState.Read);
        states[exact.ExternalId].ShouldBe(SourceReadState.Read);
        states[newer.ExternalId].ShouldBe(SourceReadState.Unread);
        var info = _slack.RequestsFor(SlackApiMethods.ConversationsInfo).ShouldHaveSingleItem();
        info.HttpMethod.ShouldBe(HttpMethod.Post);
        info.Form["channel"].ShouldBe(DirectChannel);
        info.Form.Keys.ShouldBe(["channel"]);
        info.AuthorizationParameter.ShouldBe(Token);
    }

    [Test]
    public async Task A_group_conversation_gets_the_read_state_like_a_direct_one()
    {
        Conversations(SlackJson.Mpim("G0GROUP1"));
        Info("G0GROUP1", Ts(10));
        var note = new ChatReadStateCandidate($"G0GROUP1:{Ts(20)}", ChatContext.GroupMessage, null, false);

        var result = await FetchAsync([note]);

        result.ReadStates!.ReadStates[note.ExternalId].ShouldBe(SourceReadState.Read);
    }

    [Test]
    public async Task A_thread_reply_in_a_direct_conversation_gets_no_read_state_and_no_info_call()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        Info(DirectChannel, Ts(1));
        var reply = new ChatReadStateCandidate($"{DirectChannel}:{Ts(20)}", ChatContext.DirectMessage, Ts(30), false);
        var threadReply = new ChatReadStateCandidate($"{DirectChannel}:{Ts(15)}", ChatContext.ThreadReply, Ts(30), false);

        var result = await FetchAsync([reply, threadReply]);

        result.ReadStates!.ReadStates.ShouldBeEmpty();
        _slack.RequestsFor(SlackApiMethods.ConversationsInfo).ShouldBeEmpty();
    }

    [Test]
    public async Task A_channel_mention_gets_no_info_call_and_no_read_state()
    {
        var mention = new ChatReadStateCandidate($"{Channel}:{Ts(20)}", ChatContext.Mention, null, false);

        var result = await FetchAsync([mention]);

        result.ReadStates!.ReadStates.ShouldBeEmpty();
        _slack.RequestsFor(SlackApiMethods.ConversationsInfo).ShouldBeEmpty();
        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Where(request => request.Form["channel"] == Channel).ShouldBeEmpty();
    }

    [Test]
    public async Task A_direct_conversation_the_list_did_not_name_is_not_asked()
    {
        Info(DirectChannel, Ts(1));

        var result = await FetchAsync([Direct(DirectChannel, 20)]);

        result.ReadStates!.ReadStates.ShouldBeEmpty();
        _slack.RequestsFor(SlackApiMethods.ConversationsInfo).ShouldBeEmpty();
    }

    [Test]
    public async Task At_most_ten_conversations_are_asked_per_pass_those_of_the_newest_notes_first()
    {
        var channels = Enumerable.Range(1, SlackDefaults.MaxReadStateInfoCallsPerPass + 2).Select(index => $"D0CONV{index:00}").ToList();
        Conversations(channels.Select(channel => SlackJson.Im(channel, Anna)).ToArray());
        foreach (var channel in channels)
        {
            Info(channel, Ts(1));
        }

        var notes = channels.Select((channel, index) => Direct(channel, 10 + index)).ToList();

        var result = await FetchAsync(notes);

        _slack.RequestsFor(SlackApiMethods.ConversationsInfo).Select(request => request.Form["channel"])
            .ShouldBe(channels.Take(SlackDefaults.MaxReadStateInfoCallsPerPass));
        result.ReadStates!.ReadStates.Count.ShouldBe(SlackDefaults.MaxReadStateInfoCallsPerPass);
    }

    [Test]
    public async Task A_rate_limit_on_info_ends_the_info_calls_but_keeps_the_pass_its_cursors_and_its_error()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna), SlackJson.Im("D0CONV02", Anna));
        History(DirectChannel, Message(5, Anna, "hello"));
        _infos[DirectChannel] = _ => FakeSlackAnswer.RateLimited(120);
        _infos["D0CONV02"] = _ => FakeSlackAnswer.RateLimited(120);

        var result = await FetchAsync([Direct(DirectChannel, 20), Direct("D0CONV02", 30)]);

        _slack.RequestsFor(SlackApiMethods.ConversationsInfo).Count.ShouldBe(1);
        result.LastError.ShouldBeNull();
        result.SignInRequired.ShouldBeFalse();
        result.Messages.ShouldHaveSingleItem();
        result.Cursors.Where(cursor => cursor.CursorKind == ChatCursorKind.Conversation).ShouldAllBe(cursor => cursor.LastPolledUtc == Now);
        result.ReadStates!.ReadStates.ShouldBeEmpty();
        _logs.AllText.ShouldAllBe(text => !text.Contains("hello", StringComparison.Ordinal) && !text.Contains(Token, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_refused_token_on_info_asks_for_a_new_sign_in_like_any_refused_call()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        _infos[DirectChannel] = _ => FakeSlackAnswer.Error("token_revoked");

        var result = await FetchAsync([Direct(DirectChannel, 20)]);

        result.SignInRequired.ShouldBeTrue();
    }

    [Test]
    public async Task A_malformed_last_read_gives_no_read_state()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        Info(DirectChannel, "not-a-ts");

        var result = await FetchAsync([Direct(DirectChannel, 20)]);

        result.ReadStates!.ReadStates.ShouldBeEmpty();
    }

    [Test]
    public async Task A_direct_note_is_answered_by_a_later_own_message_in_its_conversation()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Self, "my answer"));
        var answered = Direct(DirectChannel, 20);
        var later = Direct(DirectChannel, 1);

        var result = await FetchAsync([answered, later]);

        result.ReadStates!.Answered.ShouldBe([answered.ExternalId]);
    }

    [Test]
    public async Task An_app_post_made_with_the_owners_token_is_no_answer()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, SlackJson.Message(Ts(2), Self, "auto reply", botId: "B0APP001"));

        var result = await FetchAsync([Direct(DirectChannel, 20)]);

        result.ReadStates!.Answered.ShouldBeEmpty();
    }

    [Test]
    public async Task A_note_already_answered_needs_nothing()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Self, "my answer"));
        var note = Direct(DirectChannel, 20) with { SourceAnswered = true };

        var result = await FetchAsync([note]);

        result.ReadStates!.Answered.ShouldBeEmpty();
    }

    [Test]
    public async Task A_channel_mention_is_answered_by_an_own_reply_in_its_followed_thread_but_not_by_one_in_another_thread()
    {
        var thread = ThreadCursor(Channel, threadMinutesAgo: 30, lastMinutesAgo: 25);
        Replies(Channel,
            Message(30, Anna, "parent", threadMinutesAgo: 30, replyCount: 1),
            Message(3, Self, "my answer", threadMinutesAgo: 30));
        var inThread = new ChatReadStateCandidate($"{Channel}:{Ts(30)}", ChatContext.Mention, null, false);
        var otherThread = new ChatReadStateCandidate($"{Channel}:{Ts(40)}", ChatContext.Mention, null, false);

        var result = await FetchAsync([inThread, otherThread], [thread]);

        result.ReadStates!.Answered.ShouldBe([inThread.ExternalId]);
    }

    [Test]
    public async Task An_own_message_found_by_search_answers_a_mention_in_the_thread_it_sits_in()
    {
        _slack.On(SlackApiMethods.SearchMessages, request => FakeSlackAnswer.Json(
            request.Form["query"].StartsWith(OwnQueryStart, StringComparison.Ordinal)
                ? SlackJson.Search(1, 1, SlackJson.Match(Channel, "general", Ts(3), Self, "my answer"))
                : SlackJson.Search(1, 1)));
        Replies(Channel, Message(30, Anna, "parent", threadMinutesAgo: 30, replyCount: 1));
        var mention = new ChatReadStateCandidate($"{Channel}:{Ts(30)}", ChatContext.Mention, null, false);

        var result = await FetchAsync([mention]);

        result.ReadStates!.Answered.ShouldBe([mention.ExternalId]);
    }

    [Test]
    public async Task A_new_direct_message_answered_in_the_same_pass_is_handed_out_as_answered()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        History(DirectChannel, Message(2, Self, "my answer"), Message(5, Anna, "question"));

        var result = await FetchAsync([Direct(DirectChannel, 40)]);

        result.Messages.ShouldHaveSingleItem().AnsweredAtCapture.ShouldBeTrue();
    }

    [Test]
    public async Task Without_a_request_no_read_state_is_asked_or_returned()
    {
        Conversations(SlackJson.Im(DirectChannel, Anna));
        Info(DirectChannel, Ts(1));

        var result = await _reader.FetchNewAsync(
            Account(), MailboxCredential.AccessToken(Token), SourceProcessingMode.Distill, [], NoIds, NoIds, CancellationToken.None);

        result.ReadStates.ShouldBeNull();
        _slack.RequestsFor(SlackApiMethods.ConversationsInfo).ShouldBeEmpty();
    }

    [Test]
    public async Task The_recheck_of_a_direct_note_asks_info_and_one_history_page_after_the_message()
    {
        Info(DirectChannel, Ts(10));
        History(DirectChannel, Message(2, Self, "my answer"));
        var note = Direct(DirectChannel, 20);

        var check = await RecheckAsync([note]);

        check.ReadStates[note.ExternalId].ShouldBe(SourceReadState.Read);
        check.Answered.ShouldBe([note.ExternalId]);
        var history = _slack.RequestsFor(SlackApiMethods.ConversationsHistory).ShouldHaveSingleItem();
        history.Form["channel"].ShouldBe(DirectChannel);
        history.Form["oldest"].ShouldBe(Ts(20));
        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).ShouldBeEmpty();
        _slack.RequestsFor(SlackApiMethods.UsersConversations).ShouldBeEmpty();
    }

    [Test]
    public async Task The_recheck_does_not_count_an_app_post_made_with_the_owners_token_as_an_answer()
    {
        Info(DirectChannel, Ts(10));
        History(DirectChannel, SlackJson.Message(Ts(2), Self, "auto reply", botId: "B0APP001"));
        var note = Direct(DirectChannel, 20);

        var check = await RecheckAsync([note]);

        check.Answered.ShouldBeEmpty();
    }

    [Test]
    public async Task The_recheck_of_a_channel_note_reads_one_replies_page_of_its_thread_and_never_asks_info_or_history()
    {
        Replies(Channel,
            Message(30, Anna, "parent", threadMinutesAgo: 30, replyCount: 1),
            Message(3, Self, "my answer", threadMinutesAgo: 30));
        var note = new ChatReadStateCandidate($"{Channel}:{Ts(30)}", ChatContext.Mention, null, false);

        var check = await RecheckAsync([note]);

        check.Answered.ShouldBe([note.ExternalId]);
        check.ReadStates.ShouldBeEmpty();
        var replies = _slack.RequestsFor(SlackApiMethods.ConversationsReplies).ShouldHaveSingleItem();
        replies.Form["ts"].ShouldBe(Ts(30));
        replies.Form["oldest"].ShouldBe(Ts(30));
        _slack.RequestsFor(SlackApiMethods.ConversationsInfo).ShouldBeEmpty();
        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).ShouldBeEmpty();
    }

    [Test]
    public async Task The_recheck_of_a_thread_reply_asks_the_replies_of_its_thread()
    {
        Replies(Channel,
            Message(30, Anna, "parent", threadMinutesAgo: 30, replyCount: 2),
            Message(20, Anna, "question", threadMinutesAgo: 30),
            Message(3, Self, "my answer", threadMinutesAgo: 30));
        var note = new ChatReadStateCandidate($"{Channel}:{Ts(20)}", ChatContext.ThreadReply, Ts(30), false);

        var check = await RecheckAsync([note]);

        check.Answered.ShouldBe([note.ExternalId]);
        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).ShouldHaveSingleItem().Form["ts"].ShouldBe(Ts(30));
    }

    [Test]
    public async Task A_refused_token_during_the_recheck_says_so_and_nothing_else()
    {
        _infos[DirectChannel] = _ => FakeSlackAnswer.Error("invalid_auth");

        var check = await RecheckAsync([Direct(DirectChannel, 20)]);

        check.SignInRequired.ShouldBeTrue();
        check.ReadStates.ShouldBeEmpty();
        check.Answered.ShouldBeEmpty();
    }

    [Test]
    public async Task The_recheck_asks_about_at_most_five_notes()
    {
        var notes = Enumerable.Range(1, SlackDefaults.MaxRecheckCandidates + 2)
            .Select(index => new ChatReadStateCandidate($"{Channel}:{Ts(10 + index)}", ChatContext.Mention, null, false))
            .ToList();

        await RecheckAsync(notes);

        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Count.ShouldBe(SlackDefaults.MaxRecheckCandidates);
    }

    [Test]
    public async Task An_account_without_a_valid_own_user_id_is_not_rechecked()
    {
        var account = Account();
        account.ExternalUserId = null;

        var check = await _reader.CheckReadStatesAsync(
            account, MailboxCredential.AccessToken(Token), [Direct(DirectChannel, 20)], CancellationToken.None);

        check.ReadStates.ShouldBeEmpty();
        _slack.Requests.ShouldBeEmpty();
    }

    private Task<ChatFetchResult> FetchAsync(IReadOnlyList<ChatReadStateCandidate> readState, IReadOnlyList<ChatCursor>? cursors = null) =>
        _reader.FetchNewAsync(
            Account(), MailboxCredential.AccessToken(Token), SourceProcessingMode.Distill, cursors ?? [], NoIds, NoIds, CancellationToken.None,
            readState);

    private Task<ChatReadStateCheck> RecheckAsync(IReadOnlyList<ChatReadStateCandidate> candidates) =>
        _reader.CheckReadStatesAsync(Account(), MailboxCredential.AccessToken(Token), candidates, CancellationToken.None);

    private void Conversations(params object[] channels) => _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, channels));

    private void Info(string channel, string lastRead) =>
        _infos[channel] = _ => FakeSlackAnswer.Json(SlackJson.ConversationInfo(channel, lastRead));

    private void History(string channel, params object[] newestFirst) =>
        _histories[channel] = _ => FakeSlackAnswer.Json(SlackJson.History(null, newestFirst));

    private void Replies(string channel, params object[] oldestFirst) =>
        _replies[channel] = _ => FakeSlackAnswer.Json(SlackJson.Replies(oldestFirst));

    private static ChatReadStateCandidate Direct(string channel, int minutesAgo) =>
        new($"{channel}:{Ts(minutesAgo)}", ChatContext.DirectMessage, null, false);

    private static object Message(int minutesAgo, string? user, string text, int? threadMinutesAgo = null, int? replyCount = null) =>
        SlackJson.Message(Ts(minutesAgo), user, text, threadMinutesAgo is { } thread ? Ts(thread) : null, replyCount);

    private static string Ts(int minutesAgo) => SlackTimestamp.FromUtc(Now.AddMinutes(-minutesAgo));

    private static SourceAccount Account() => new()
    {
        Id = AccountId, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack", Host = "example.slack.com",
        UserName = "me", IsEnabled = true, ExternalTeamId = "T0TEAM01", ExternalUserId = Self,
    };

    private static ChatCursor ThreadCursor(string conversationId, int threadMinutesAgo, int lastMinutesAgo) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.Thread, ConversationId = conversationId,
        ThreadTs = Ts(threadMinutesAgo), ConversationLabel = "#general", LastTs = Ts(lastMinutesAgo), FollowUntilUtc = Now.AddDays(1),
    };
}
