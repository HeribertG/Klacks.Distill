// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The read state and the answered flag of Telegram notes (feature F37): read from the chat's <c>read_inbox_max_id</c> only for chats the
/// session saw, answered by a later own message in a private chat and only by a reply in a group, the bounded extra calls, the state at
/// capture, and the recheck on the owner's return.
/// </summary>
[TestFixture]
public class TelegramChatReaderReadStateTests
{
    private const string GroupHistoryPrefix = FakeTelegramConnection.History + ":s";

    private static readonly DateTime Connected = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    private FakeTelegram _world = null!;
    private TelegramReaderHarness _harness = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new FakeTelegram();
        _harness = new TelegramReaderHarness(_world, Connected);
    }

    [Test]
    public async Task A_note_is_read_up_to_the_chats_read_inbox_max_id_and_unread_above_it_and_an_unseen_chat_gets_no_state()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 10, 2000, "first"));
        anna.Messages.Add(Msg(2, 11, 2000, "second"));
        anna.ReadInboxMaxId = 1;

        var result = await _harness.PassAsync(readState: [Note("u2000:1"), Note("u2000:2"), Note("u2001:5")]);

        result.ReadStates.ShouldNotBeNull();
        result.ReadStates.ReadStates.ShouldBe(
            new Dictionary<string, SourceReadState> { ["u2000:1"] = SourceReadState.Read, ["u2000:2"] = SourceReadState.Unread },
            ignoreOrder: true);
        result.ReadStates.Answered.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_read_state_request_nothing_is_reported_and_nothing_is_marked_at_capture()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 10, 2000, "first"));
        anna.ReadInboxMaxId = 1;

        var result = await _harness.PassAsync();

        result.ReadStates.ShouldBeNull();
        result.Messages.Single().ReadStateAtCapture.ShouldBe(SourceReadState.Unknown);
    }

    [Test]
    public async Task A_private_note_is_answered_by_a_later_own_message_in_a_history_page()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 10, 2000, "question"));
        anna.Messages.Add(Msg(2, 11, FakeTelegram.SelfUserId, "answer") with { Outgoing = true });
        anna.Messages.Add(Msg(3, 12, 2000, "thanks"));

        var result = await _harness.PassAsync(readState: [Note("u2000:1"), Note("u2000:3")]);

        result.ReadStates!.Answered.ShouldBe(["u2000:1"]);
    }

    [Test]
    public async Task A_private_note_is_answered_by_the_chats_own_top_message_without_a_history_call()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 10, 2000, "question"));
        anna.Messages.Add(Msg(2, 11, FakeTelegram.SelfUserId, "answer") with { Outgoing = true });
        await _harness.PassAsync();
        var historyCalls = _world.CallCount(FakeTelegramConnection.History);

        var result = await _harness.PassAsync(readState: [Note("u2000:1")]);

        result.ReadStates!.Answered.ShouldBe(["u2000:1"]);
        _world.CallCount(FakeTelegramConnection.History).ShouldBe(historyCalls);
    }

    [Test]
    public async Task A_group_note_is_answered_only_by_an_own_reply_to_it_not_by_another_own_message()
    {
        var team = TeamWithMentions(4000, 1, 4);
        team.Messages.Add(Msg(5, 20, FakeTelegram.SelfUserId, "re 1") with { Outgoing = true, IsReply = true, ReplyToId = 1 });
        team.Messages.Add(Msg(6, 21, FakeTelegram.SelfUserId, "unrelated") with { Outgoing = true });

        var result = await _harness.PassAsync(readState: [Note("s4000:1"), Note("s4000:4")]);

        result.ReadStates!.Answered.ShouldBe(["s4000:1"]);
        _world.Calls.Count(call => call.StartsWith(GroupHistoryPrefix, StringComparison.Ordinal)).ShouldBe(1);
    }

    [Test]
    public async Task A_failed_answer_check_in_a_group_leaves_the_read_and_the_account_without_an_error()
    {
        var team = TeamWithMentions(4000, 1);
        team.Messages.Add(Msg(2, 20, 2002, "chatter"));
        _world.FailNext(FakeTelegramConnection.History, new TelegramCallException(TelegramErrorKind.Unreachable));

        var result = await _harness.PassAsync(readState: [Note("s4000:1")]);

        result.LastError.ShouldBeNull();
        result.Messages.ShouldHaveSingleItem().ExternalId.ShouldBe("s4000:1");
        result.ReadStates!.Answered.ShouldBeEmpty();
    }

    [Test]
    public async Task At_most_the_capped_number_of_groups_is_searched_for_own_replies_in_one_pass()
    {
        var notes = new List<ChatReadStateCandidate>();
        for (var group = 0; group < TelegramDefaults.MaxAnsweredChecksPerPass + 2; group++)
        {
            var id = 4000 + group;
            var team = TeamWithMentions(id, 1);
            team.Messages.Add(Msg(2, 20 + group, 2002, "chatter"));
            notes.Add(Note($"s{id}:1"));
        }

        await _harness.PassAsync(readState: notes);

        _world.Calls.Count(call => call.StartsWith(GroupHistoryPrefix, StringComparison.Ordinal))
            .ShouldBe(TelegramDefaults.MaxAnsweredChecksPerPass);
    }

    [Test]
    public async Task A_note_already_answered_takes_no_extra_call_and_is_not_reported_again()
    {
        var team = TeamWithMentions(4000, 1);
        team.Messages.Add(Msg(2, 20, FakeTelegram.SelfUserId, "re 1") with { Outgoing = true, IsReply = true, ReplyToId = 1 });

        var result = await _harness.PassAsync(readState: [Note("s4000:1") with { SourceAnswered = true }]);

        result.ReadStates!.Answered.ShouldBeEmpty();
        _world.Calls.ShouldNotContain(call => call.StartsWith(GroupHistoryPrefix, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_message_captured_while_the_read_state_is_asked_carries_its_state_of_the_moment()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 10, 2000, "read already"));
        anna.Messages.Add(Msg(2, 11, 2000, "not yet"));
        anna.ReadInboxMaxId = 1;

        var result = await _harness.PassAsync(readState: []);

        result.Messages.Select(message => (message.ExternalId, message.ReadStateAtCapture)).ShouldBe(
            [("u2000:1", SourceReadState.Read), ("u2000:2", SourceReadState.Unread)]);
    }

    [Test]
    public async Task The_recheck_finds_the_chat_reads_no_text_and_reports_read_and_answered()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 10, 2000, "question"));
        anna.Messages.Add(Msg(2, 11, FakeTelegram.SelfUserId, "answer") with { Outgoing = true });
        anna.Messages.Add(Msg(3, 12, 2000, "thanks"));
        anna.ReadInboxMaxId = 3;

        var check = await _harness.CheckAsync([Note("u2000:1")]);

        check.SignInRequired.ShouldBeFalse();
        check.ReadStates.ShouldBe(new Dictionary<string, SourceReadState> { ["u2000:1"] = SourceReadState.Read }, ignoreOrder: true);
        check.Answered.ShouldBe(["u2000:1"]);
        var request = _world.Requests.Single();
        request.ReadMode.ShouldBe(NotificationReadMode.None);
        request.Purpose.ShouldBe(TelegramConnectionPurpose.Pass);
        _world.CallCount(FakeTelegramConnection.History).ShouldBe(1);
    }

    [Test]
    public async Task The_recheck_asks_nothing_while_the_flood_gate_is_closed()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "question"));
        _harness.FloodGate.Close(_harness.Account.Id, Connected.AddMinutes(30));

        var check = await _harness.CheckAsync([Note("u2000:1")]);

        check.ReadStates.ShouldBeEmpty();
        check.Answered.ShouldBeEmpty();
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_recheck_reports_a_refused_sign_in_when_the_session_is_lost()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "question"));
        _world.FailNext(FakeTelegramConnection.Pinned, new TelegramCallException(TelegramErrorKind.SignInRequired));

        var check = await _harness.CheckAsync([Note("u2000:1")]);

        check.SignInRequired.ShouldBeTrue();
    }

    [Test]
    public async Task A_flood_wait_during_the_recheck_closes_the_flood_gate_and_keeps_what_was_found()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 10, 2000, "question"));
        anna.Messages.Add(Msg(2, 11, 2000, "more"));
        anna.ReadInboxMaxId = 2;
        _world.FailNext(FakeTelegramConnection.History, new TelegramCallException(TelegramErrorKind.FloodWait, 60));

        var check = await _harness.CheckAsync([Note("u2000:1")]);

        check.ReadStates.ShouldBe(new Dictionary<string, SourceReadState> { ["u2000:1"] = SourceReadState.Read }, ignoreOrder: true);
        check.Answered.ShouldBeEmpty();
        _harness.FloodGate.ClosedUntil(_harness.Account.Id, _harness.Clock.UtcNow).ShouldNotBeNull();
    }

    private FakeTelegramChat TeamWithMentions(long id, params int[] mentionIds)
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, id, "Team");
        _world.AddUser(2002, "Cora");
        foreach (var mentionId in mentionIds)
        {
            team.Messages.Add(Msg(mentionId, mentionId, 2002, "@owner look") with { MentionsSelf = true, FoundByMentionSearch = true });
        }

        return team;
    }

    private static ChatReadStateCandidate Note(string externalId) => new(externalId, null, null, false);

    private static FakeTelegramMessage Msg(int id, int minutesAfterConnecting, long sender, string text = "") =>
        new(id, Connected.AddMinutes(minutesAfterConnecting), sender, text);
}
