// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The cases C2 to C14 of plan 1g1's section "Interruption, crash and scale", the fairness cases of its Amendment A and the search cap
/// per group of its Amendment J (only that cap gives up older mentions; a time limit or the pass's call cap gives up none): nothing after
/// the boundary is lost, nothing is delivered twice, the backlog budget holds, one busy chat never keeps the others out and the work
/// per pass is bounded, however a pass ends.
/// </summary>
[TestFixture]
public class TelegramInterruptionTests
{
    private const int PiledUpMentions = 2500;
    private const int MaxPassesWatched = 200;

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
    public async Task A_pass_cut_by_the_time_limit_keeps_every_cursor_in_front_of_what_it_did_not_handle()
    {
        AddChat(2000, "Anna", 1, 20, minutesAfterConnecting: 30);
        AddChat(2001, "Bert", 1, 20, minutesAfterConnecting: 20);
        var historyCalls = 0;
        _world.CancelWhen = call => call == FakeTelegramConnection.History && ++historyCalls == 2;

        var cut = await _harness.PassAsync();

        cut.LastError.ShouldBe(SourceAccountErrors.TelegramTimeLimit);
        cut.Messages.ShouldAllBe(message => message.ExternalId.StartsWith("u2000:", StringComparison.Ordinal));
        cut.Messages.Count.ShouldBe(20);
        _harness.CursorOf("u2000")!.LastTs.ShouldBe("20");
        _harness.CursorOf("u2001")!.LastTs.ShouldBe("0");
        _world.OpenConnections.ShouldBe(0);
        _world.CancelWhen = null;
        await DrainAsync();
        _harness.Delivered.Count.ShouldBe(40);
        _harness.Returned.Count.ShouldBe(40);
        ShouldHaveNoDuplicate();
    }

    [Test]
    public async Task A_flood_wait_stops_the_account_closes_the_gate_and_keeps_the_handled_cursors()
    {
        AddChat(2000, "Anna", 1, 10, minutesAfterConnecting: 30);
        AddChat(2001, "Bert", 1, 10, minutesAfterConnecting: 20);
        _world.FailOn(FakeTelegramConnection.History, 2, new TelegramCallException(TelegramErrorKind.FloodWait, 300));

        var result = await _harness.PassAsync();

        result.LastError.ShouldBe(SourceAccountErrors.TelegramFloodWait);
        _world.Calls.ShouldContain($"{FakeTelegramConnection.History}:u2001");
        _harness.FloodGate.ClosedUntil(_harness.Account.Id, _harness.Clock.UtcNow).ShouldBe(_harness.Clock.UtcNow.AddSeconds(300));
        result.Messages.Select(Id).ShouldBe(Enumerable.Range(1, 10));
        result.Messages.ShouldAllBe(message => message.ExternalId.StartsWith("u2000:", StringComparison.Ordinal));
        _harness.CursorOf("u2000")!.LastTs.ShouldBe("10");
        _harness.CursorOf("u2001")!.LastTs.ShouldBe("0");
        _harness.Clock.UtcNow = _harness.Clock.UtcNow.AddSeconds(301);
        await DrainAsync();
        _harness.Delivered.Count.ShouldBe(20);
        _harness.Returned.Count.ShouldBe(20);
        ShouldHaveNoDuplicate();
    }

    [Test]
    public async Task A_closed_flood_gate_makes_no_call_at_all()
    {
        AddChat(2000, "Anna", 1, 3);
        _harness.FloodGate.Close(_harness.Account.Id, Connected.AddMinutes(30));

        var result = await _harness.PassAsync();

        result.LastError.ShouldBe(SourceAccountErrors.TelegramFloodWait);
        _world.Calls.ShouldBeEmpty();
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_off_for_weeks_reads_on_from_its_cursors_oldest_first_fifty_per_pass_without_a_new_backlog()
    {
        var anna = AddChat(2000, "Anna", 1, 2);
        await _harness.PassAsync();
        _harness.Clock.UtcNow = _harness.Clock.UtcNow.AddDays(30);
        for (var id = 3; id <= 132; id++)
        {
            anna.Messages.Add(new FakeTelegramMessage(id, _harness.Clock.UtcNow.AddMinutes(-200 + id), 2000, "while off"));
        }

        var first = await _harness.PassAsync();

        _harness.Account.ChatBacklogClosedUtc.ShouldNotBeNull();
        first.Messages.Count.ShouldBe(TelegramDefaults.MaxNewMessagesPerPass);
        first.Messages.Select(Id).ShouldBe(Enumerable.Range(3, 50));
        first.Messages.ShouldAllBe(message => !message.IsChatBacklog);
        await DrainAsync();
        _harness.Delivered.Select(Id).ShouldBe(Enumerable.Range(1, 132));
    }

    [Test]
    public async Task Three_thousand_dialogs_cost_at_most_six_list_calls_and_forty_peer_calls()
    {
        for (var user = 0; user < 3000; user++)
        {
            AddChat(10_000 + user, $"User {user}", 1, 1, minutesAfterConnecting: 10 + user);
        }

        await _harness.PassAsync();

        (_world.CallCount(FakeTelegramConnection.Dialogs) + _world.CallCount(FakeTelegramConnection.Pinned))
            .ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxDialogPages + TelegramDefaults.PinnedDialogCalls);
        (_world.CallCount(FakeTelegramConnection.Backlog) + _world.CallCount(FakeTelegramConnection.History) + _world.CallCount(FakeTelegramConnection.Search))
            .ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPeerCallsPerPass);
    }

    [Test]
    public async Task A_chat_with_thousands_of_new_messages_is_delivered_completely_and_in_order_over_several_passes()
    {
        var anna = AddChat(2000, "Anna", 1, 1);
        await _harness.PassAsync();
        for (var id = 2; id <= 2001; id++)
        {
            anna.Messages.Add(new FakeTelegramMessage(id, Connected.AddMinutes(10).AddSeconds(id), 2000, "burst"));
        }

        await DrainAsync(maxPasses: 60);

        _harness.Delivered.Select(Id).ShouldBe(Enumerable.Range(1, 2001));
    }

    [Test]
    public async Task A_flood_in_one_chat_does_not_delay_a_message_in_another_and_drains_without_loss_or_duplicates()
    {
        var bot = _world.AddPrivate(2100, "Ada Bot", isBot: true);
        for (var id = 1; id <= 400; id++)
        {
            bot.Messages.Add(new FakeTelegramMessage(id, Connected.AddMinutes(10).AddSeconds(id), 2100, "alert"));
        }

        _world.AddPrivate(2000, "Anna").Messages.Add(new FakeTelegramMessage(1, Connected.AddMinutes(12), 2000, "are you there?"));

        var first = await _harness.PassAsync();

        first.Messages.ShouldContain(message => message.ExternalId == "u2000:1");
        await DrainAsync();
        _harness.Delivered.Count.ShouldBe(401);
        _harness.Returned.Count.ShouldBe(401);
        ShouldHaveNoDuplicate();
        _harness.Delivered.Where(message => message.ExternalId.StartsWith("u2100:", StringComparison.Ordinal)).Select(Id)
            .ShouldBe(Enumerable.Range(1, 400));
    }

    [Test]
    public async Task Many_backlog_messages_in_one_chat_leave_room_in_the_budget_for_another_chat()
    {
        AddChat(2000, "Anna", 1, 60, minutesAfterConnecting: -60 * 24 * 2);
        AddChat(2001, "Bert", 1, 5, minutesAfterConnecting: -60 * 24 * 3);

        await DrainAsync();

        _harness.Delivered.Count(message => message.ExternalId.StartsWith("u2001:", StringComparison.Ordinal)).ShouldBe(5);
        _harness.Delivered.Count(message => message.IsChatBacklog).ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _harness.Account.ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
    }

    [Test]
    public async Task A_first_read_takes_the_newest_backlog_of_a_busy_chat_in_turns_with_another_chat_and_never_fetches_it_again()
    {
        const int backlogMessages = 2500;
        var boundary = ChatBacklog.BoundaryFor(Connected);
        var anna = _world.AddPrivate(2000, "Anna");
        for (var id = 1; id <= backlogMessages; id++)
        {
            anna.Messages.Add(new FakeTelegramMessage(id, boundary.AddMinutes(-4 * (backlogMessages + 1 - id)), 2000, "before"));
        }

        anna.Messages.Add(new FakeTelegramMessage(backlogMessages + 1, Connected.AddMinutes(10), 2000, "after connecting"));
        _world.AddPrivate(2001, "Bert").Messages.Add(new FakeTelegramMessage(1, boundary.AddDays(-1), 2001, "a day before"));

        var first = await _harness.PassAsync();

        first.Messages.ShouldAllBe(message => message.IsChatBacklog);
        first.Messages.Count.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        first.Messages.ShouldContain(message => message.ExternalId == "u2001:1");
        first.Messages.Where(message => message.ExternalId.StartsWith("u2000:", StringComparison.Ordinal)).Select(Id).Order()
            .ShouldBe(Enumerable.Range(backlogMessages + 2 - SlackDefaults.FirstRunBacklogMessages, SlackDefaults.FirstRunBacklogMessages - 1));
        _world.CallCount(FakeTelegramConnection.Backlog).ShouldBe(2);
        _world.Fetched.Count(fetch => fetch.PeerKey == "u2000" && fetch.DateUtc < boundary).ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _harness.Account.ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        var fetchedInFirstPass = _world.Fetched.Count;

        var second = await _harness.PassAsync();

        second.Messages.Select(message => message.ExternalId).ShouldBe([$"u2000:{backlogMessages + 1}"]);
        await DrainAsync();
        _world.Fetched.Skip(fetchedInFirstPass).ShouldNotContain(fetch => fetch.DateUtc < boundary);
        _harness.Account.ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        ShouldHaveNoDuplicate();
    }

    [Test]
    public async Task A_first_pass_cut_by_the_time_limit_never_spends_the_backlog_budget_twice()
    {
        var boundary = ChatBacklog.BoundaryFor(Connected);
        AddBacklogChat(2000, "Anna", 120, boundary, newestMinutesBefore: 1);
        AddBacklogChat(2001, "Bert", 5, boundary, newestMinutesBefore: 60);
        var backlogCalls = 0;
        _world.CancelWhen = call => call == FakeTelegramConnection.Backlog && ++backlogCalls == 2;

        var cut = await _harness.PassAsync();

        cut.LastError.ShouldBe(SourceAccountErrors.TelegramTimeLimit);
        cut.Messages.Count.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _world.CancelWhen = null;
        await DrainAsync();
        _harness.Delivered.Count(message => message.IsChatBacklog).ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _harness.Account.ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        ShouldHaveNoDuplicate();
    }

    [Test]
    public async Task A_first_pass_that_stopped_before_its_cursors_were_stored_never_spends_the_backlog_budget_twice()
    {
        var boundary = ChatBacklog.BoundaryFor(Connected);
        AddBacklogChat(2000, "Anna", 120, boundary, newestMinutesBefore: 1);
        AddBacklogChat(2001, "Bert", 5, boundary, newestMinutesBefore: 60);

        var first = await _harness.PassAsync(storeCursors: false);

        first.Messages.Count.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _harness.Cursors.ShouldBeEmpty();
        await DrainAsync();
        _harness.Delivered.Count(message => message.IsChatBacklog).ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _harness.Account.ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _harness.CursorOf("u2000")!.LastTs.ShouldBe("120");
    }

    [Test]
    public async Task A_cursor_never_passes_a_mention_the_pass_did_not_take()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        for (var id = 1; id <= 60; id++)
        {
            team.Messages.Add(new FakeTelegramMessage(id, Connected.AddMinutes(10).AddSeconds(id), 2002, "@owner", MentionsSelf: true, FoundByMentionSearch: true));
        }

        team.Messages.Add(new FakeTelegramMessage(61, Connected.AddMinutes(20), 2002, "chatter"));

        var first = await _harness.PassAsync();

        first.Messages.Count.ShouldBe(TelegramDefaults.MaxNewMessagesPerPass);
        _harness.CursorOf("s4000")!.LastTs.ShouldBe("50");
        await DrainAsync();
        _harness.Delivered.Select(Id).ShouldBe(Enumerable.Range(1, 60));
        _harness.CursorOf("s4000")!.LastTs.ShouldBe("61");
    }

    [Test]
    public async Task Thousands_of_mentions_above_a_group_cursor_drain_without_a_duplicate_and_the_group_never_stays_blocked()
    {
        var team = await MentionGroupWithCursorAsync(4000);
        AddMentions(team, 2, PiledUpMentions + 1, Connected.AddMinutes(10));

        await DrainAsync(maxPasses: 30);

        ShouldHaveNoDuplicate();
        _harness.CursorOf("s4000")!.LastTs.ShouldBe((PiledUpMentions + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task Of_mentions_piled_up_beyond_what_one_pass_may_search_in_a_group_exactly_the_newest_arrive()
    {
        var team = await MentionGroupWithCursorAsync(4000);
        AddMentions(team, 2, PiledUpMentions + 1, Connected.AddMinutes(10));

        await DrainAsync(maxPasses: 30);

        var reachable = TelegramDefaults.MaxSearchCallsPerGroupPerPass * TelegramDefaults.HistoryPageSize;
        _harness.Delivered.Where(message => message.ExternalId.StartsWith("s4000:", StringComparison.Ordinal)).Select(Id)
            .ShouldBe([1, .. Enumerable.Range(PiledUpMentions + 2 - reachable, reachable)]);
    }

    [Test]
    public async Task A_private_chat_reads_at_most_its_page_cap_in_a_pass_and_the_rest_follows_later()
    {
        var anna = AddChat(2000, "Anna", 1, 1, minutesAfterConnecting: 1);
        var bert = AddChat(2001, "Bert", 1, 1, minutesAfterConnecting: 2);
        await DrainAsync();
        for (var id = 2; id <= 2001; id++)
        {
            anna.Messages.Add(new FakeTelegramMessage(id, Connected.AddMinutes(60).AddSeconds(id), FakeTelegram.SelfUserId, "own", Outgoing: true));
        }

        anna.Messages.Add(new FakeTelegramMessage(2002, Connected.AddMinutes(120), 2000, "after my own"));
        bert.Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(30), 2001, "older but waiting"));
        var callsBefore = _world.Calls.Count;

        var result = await _harness.PassAsync();

        _world.Calls.Skip(callsBefore).Count(call => call == $"{FakeTelegramConnection.History}:u2000")
            .ShouldBe(TelegramDefaults.MaxHistoryPagesPerChatPerPass);
        result.Messages.Select(message => message.ExternalId).ShouldBe(["u2001:2"]);
        _harness.CursorOf("u2000")!.LastTs.ShouldBe(
            (1 + (TelegramDefaults.MaxHistoryPagesPerChatPerPass * TelegramDefaults.HistoryPageSize)).ToString(System.Globalization.CultureInfo.InvariantCulture));
        var passes = 1;
        while (!_harness.Delivered.Any(message => message.ExternalId == "u2000:2002") && passes < 20)
        {
            await _harness.PassAsync();
            passes++;
        }

        passes.ShouldBe(9);
        _harness.CursorOf("u2000")!.LastTs.ShouldBe("2002");
        ShouldHaveNoDuplicate();
    }

    [Test]
    public async Task The_priority_turn_never_spends_the_calls_reserved_for_the_chats_polled_longest_ago()
    {
        const int busyChats = 28;
        const int lateChats = TelegramDefaults.ReservedOldestPolledCalls;
        var busy = Enumerable.Range(0, busyChats).Select(user => AddChat(10_000 + user, $"Busy {user}", 1, 1)).ToList();
        var heavy = AddChat(20_000, "Heavy", 1, 1);
        var late = Enumerable.Range(0, lateChats).Select(user => AddChat(30_000 + user, $"Late {user}", 1, 1)).ToList();
        await DrainAsync();
        _harness.Cursors.Count(cursor => cursor.CursorKind == ChatCursorKind.Conversation).ShouldBe(busyChats + 1 + lateChats);
        for (var user = 0; user < busyChats; user++)
        {
            busy[user].Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(200 + user), 10_000 + user, "busy"));
        }

        for (var id = 2; id <= 301; id++)
        {
            heavy.Messages.Add(new FakeTelegramMessage(id, Connected.AddMinutes(150).AddSeconds(id), FakeTelegram.SelfUserId, "own", Outgoing: true));
        }

        for (var user = 0; user < lateChats; user++)
        {
            late[user].Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(100 + user), 30_000 + user, "late"));
        }

        var callsBefore = _world.Calls.Count;

        var result = await _harness.PassAsync();

        var calls = _world.Calls.Skip(callsBefore).ToList();
        calls.Count(call => call == $"{FakeTelegramConnection.History}:u20000")
            .ShouldBe(TelegramDefaults.MaxPriorityCallsPerPass - busyChats);
        result.Messages.Count(message => message.ExternalId.StartsWith("u3", StringComparison.Ordinal)).ShouldBe(lateChats);
        calls.Count(call => call.StartsWith(FakeTelegramConnection.History, StringComparison.Ordinal)).ShouldBe(TelegramDefaults.MaxPeerCallsPerPass);
    }

    [Test]
    public async Task A_full_search_page_holding_an_unmappable_item_does_not_end_the_search()
    {
        var team = await MentionGroupWithCursorAsync(4000);
        AddMentions(team, 2, 101, Connected.AddMinutes(10));
        team.Messages[team.Messages.FindIndex(message => message.Id == 60)] = Unmappable(60, Connected.AddMinutes(10), inMentionSearch: true);

        await DrainAsync();

        _harness.Delivered.Select(Id).ShouldBe([1, .. Enumerable.Range(2, 100).Where(id => id != 60)]);
        ShouldHaveNoDuplicate();
    }

    [Test]
    public async Task A_full_search_page_whose_items_all_map_to_nothing_is_not_the_end()
    {
        var team = await MentionGroupWithCursorAsync(4000);
        AddMentions(team, 2, 51, Connected.AddMinutes(10));
        for (var id = 52; id <= 101; id++)
        {
            team.Messages.Add(Unmappable(id, Connected.AddMinutes(20), inMentionSearch: true));
        }

        await DrainAsync();

        _harness.Delivered.Select(Id).ShouldBe(Enumerable.Range(1, 51));
        _harness.CursorOf("s4000")!.LastTs.ShouldBe("101");
    }

    [Test]
    public async Task A_full_history_page_of_messages_that_map_to_nothing_does_not_end_the_walk()
    {
        var anna = AddChat(2000, "Anna", 1, 1);
        await _harness.PassAsync();
        for (var id = 2; id <= 51; id++)
        {
            anna.Messages.Add(Unmappable(id, Connected.AddMinutes(20), inMentionSearch: false));
        }

        for (var id = 52; id <= 60; id++)
        {
            anna.Messages.Add(new FakeTelegramMessage(id, Connected.AddMinutes(30).AddSeconds(id), 2000, "after the gap"));
        }

        await DrainAsync();

        _harness.Delivered.Select(Id).ShouldBe([1, .. Enumerable.Range(52, 9)]);
        _harness.CursorOf("u2000")!.LastTs.ShouldBe("60");
    }

    [Test]
    public async Task A_full_history_page_holding_one_unmappable_item_does_not_end_the_walk()
    {
        var anna = AddChat(2000, "Anna", 1, 1);
        await _harness.PassAsync();
        for (var id = 2; id <= 60; id++)
        {
            anna.Messages.Add(id == 30
                ? Unmappable(id, Connected.AddMinutes(20), inMentionSearch: false)
                : new FakeTelegramMessage(id, Connected.AddMinutes(20).AddSeconds(id), 2000, "m"));
        }

        await DrainAsync();

        _harness.Delivered.Select(Id).ShouldBe([1, .. Enumerable.Range(2, 59).Where(id => id != 30)]);
        _harness.CursorOf("u2000")!.LastTs.ShouldBe("60");
    }

    [Test]
    public async Task The_number_of_mentions_given_up_is_logged_with_the_account_id_only()
    {
        var capture = new LogCapture();
        _harness = new TelegramReaderHarness(_world, Connected, readerLogger: new CapturingLogger<TelegramChatReader>(capture));
        var team = await MentionGroupWithCursorAsync(4000);
        AddMentions(team, 2, PiledUpMentions + 1, Connected.AddMinutes(10));
        capture.Clear();

        await _harness.PassAsync();

        var searched = TelegramDefaults.MaxSearchCallsPerGroupPerPass * TelegramDefaults.HistoryPageSize;
        var line = capture.Entries.Where(entry => entry.Template.Contains("given up", StringComparison.Ordinal)).ShouldHaveSingleItem();
        System.Text.RegularExpressions.Regex.Matches(line.Template, @"\{(\w+)\}").Select(match => match.Groups[1].Value)
            .ShouldBe(["AccountId", "GivenUp"], ignoreOrder: true);
        line.Message.ShouldContain((PiledUpMentions - searched).ToString(System.Globalization.CultureInfo.InvariantCulture));
        line.Message.ShouldContain(_harness.Account.Id.ToString());
    }

    [Test]
    public async Task A_group_search_cut_by_the_time_limit_gives_up_no_mention()
    {
        var team = await MentionGroupWithCursorAsync(4000);
        AddMentions(team, 2, PiledUpMentions + 1, Connected.AddMinutes(10));
        var searches = 0;
        _world.CancelWhen = call => call == FakeTelegramConnection.Search && ++searches == 3;

        var cut = await _harness.PassAsync();

        cut.LastError.ShouldBe(SourceAccountErrors.TelegramTimeLimit);
        cut.Messages.ShouldBeEmpty();
        _harness.CursorOf("s4000")!.LastTs.ShouldBe("1");
    }

    [Test]
    public async Task A_group_that_cannot_get_all_its_search_calls_is_not_searched_gives_up_no_mention_and_keeps_its_turn()
    {
        var anna = AddChat(2000, "Anna", 1, 1, minutesAfterConnecting: 1);
        var groups = new List<FakeTelegramChat>();
        for (var group = 0; group < 4; group++)
        {
            var chat = _world.AddGroup(TelegramPeerKind.Supergroup, 4000 + group, $"Team {group}");
            AddMentions(chat, 1, 1, Connected.AddMinutes(2));
            groups.Add(chat);
        }

        _world.AddUser(2002, "Cora");
        await _harness.PassAsync();
        for (var group = 0; group < groups.Count; group++)
        {
            AddMentions(groups[group], 2, PiledUpMentions + 1, Connected.AddMinutes(60 - (10 * group)));
        }

        anna.Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(120), 2000, "newest"));
        var callsBefore = _world.Calls.Count;
        var polledBefore = _harness.CursorOf("s4003")!.LastPolledUtc;
        _harness.Clock.UtcNow = _harness.Clock.UtcNow.AddMinutes(30);

        await _harness.PassAsync();

        var calls = _world.Calls.Skip(callsBefore).ToList();
        foreach (var group in groups.Take(3))
        {
            calls.Count(call => call == $"{FakeTelegramConnection.Search}:{group.Peer.Key}").ShouldBe(TelegramDefaults.MaxSearchCallsPerGroupPerPass);
        }

        calls.ShouldNotContain($"{FakeTelegramConnection.Search}:s4003");
        _harness.CursorOf("s4003")!.LastTs.ShouldBe("1");
        _harness.CursorOf("s4003")!.LastPolledUtc.ShouldBe(polledBefore);
    }

    [Test]
    public async Task A_group_whose_search_was_cut_by_a_flood_wait_is_the_first_of_the_oldest_polled_turn_in_the_next_pass()
    {
        const int floodSeconds = 60;
        var busy = Enumerable.Range(0, TelegramDefaults.MaxPriorityCallsPerPass)
            .Select(user => AddChat(10_000 + user, $"Busy {user}", 1, 1, minutesAfterConnecting: 1))
            .ToList();
        var yara = AddChat(30_000, "Yara", 1, 1, minutesAfterConnecting: 1);
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        AddMentions(team, 1, 1, Connected.AddMinutes(1));
        await DrainAsync();
        var groupPolled = _harness.CursorOf("s4000")!.LastPolledUtc;
        groupPolled.ShouldNotBeNull();

        _harness.Clock.UtcNow = Connected.AddMinutes(10);
        yara.Messages.Add(new FakeTelegramMessage(2, _harness.Clock.UtcNow.AddMinutes(-1), 30_000, "polled later than the group"));
        await _harness.PassAsync();
        _harness.CursorOf("u30000")!.LastPolledUtc.ShouldBe(_harness.Clock.UtcNow);

        _harness.Clock.UtcNow = Connected.AddMinutes(20);
        AddMentions(team, 2, 4, _harness.Clock.UtcNow.AddMinutes(-1));
        _world.FailNext(FakeTelegramConnection.Search, new TelegramCallException(TelegramErrorKind.FloodWait, floodSeconds));
        var cut = await _harness.PassAsync();
        cut.LastError.ShouldBe(SourceAccountErrors.TelegramFloodWait);
        _harness.CursorOf("s4000")!.LastPolledUtc.ShouldBe(groupPolled);

        _harness.Clock.UtcNow = Connected.AddMinutes(30);
        for (var user = 0; user < busy.Count; user++)
        {
            busy[user].Messages.Add(new FakeTelegramMessage(2, _harness.Clock.UtcNow.AddSeconds(-user), 10_000 + user, "busy"));
        }

        yara.Messages.Add(new FakeTelegramMessage(3, _harness.Clock.UtcNow.AddMinutes(-9), 30_000, "waits behind the group"));
        var callsBefore = _world.Calls.Count;

        await _harness.PassAsync();

        var calls = _world.Calls.Skip(callsBefore).ToList();
        var search = calls.IndexOf($"{FakeTelegramConnection.Search}:s4000");
        search.ShouldBeGreaterThanOrEqualTo(0);
        search.ShouldBeLessThan(calls.IndexOf($"{FakeTelegramConnection.History}:u30000"));
        _harness.CursorOf("s4000")!.LastTs.ShouldBe("4");
    }

    [Test]
    public async Task A_private_chat_whose_read_was_cut_by_a_flood_wait_keeps_its_last_polled_time()
    {
        var anna = AddChat(2000, "Anna", 1, 1, minutesAfterConnecting: 1);
        await DrainAsync();
        var polled = _harness.CursorOf("u2000")!.LastPolledUtc;
        polled.ShouldNotBeNull();
        _harness.Clock.UtcNow = Connected.AddMinutes(10);
        for (var id = 2; id <= 1 + (3 * TelegramDefaults.HistoryPageSize); id++)
        {
            anna.Messages.Add(new FakeTelegramMessage(id, Connected.AddMinutes(5).AddSeconds(id), FakeTelegram.SelfUserId, "own", Outgoing: true));
        }

        _world.FailOn(
            FakeTelegramConnection.History, _world.CallCount(FakeTelegramConnection.History) + 2,
            new TelegramCallException(TelegramErrorKind.FloodWait, 60));

        var cut = await _harness.PassAsync();

        cut.LastError.ShouldBe(SourceAccountErrors.TelegramFloodWait);
        _harness.CursorOf("u2000")!.LastTs.ShouldBe((1 + TelegramDefaults.HistoryPageSize).ToString(System.Globalization.CultureInfo.InvariantCulture));
        _harness.CursorOf("u2000")!.LastPolledUtc.ShouldBe(polled);
    }

    [Test]
    public async Task A_group_reached_only_through_the_oldest_polled_turn_after_weeks_off_completes_its_search_and_the_watermark_moves()
    {
        const int privateChats = 45;
        const int mentions = 460;
        const int passesToComplete = 3;
        const int passesToDeliverAll = 116;
        var chats = Enumerable.Range(0, privateChats).Select(user => AddChat(10_000 + user, $"User {user}", 1, 1)).ToList();
        await DrainAsync();
        _harness.Clock.UtcNow = _harness.Clock.UtcNow.AddMinutes(1);
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        AddMentions(team, 1, 1, Connected.AddMinutes(30));
        await _harness.PassAsync();
        _harness.CursorOf("s4000")!.LastTs.ShouldBe("1");
        var watermark = _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc;
        _harness.Clock.UtcNow = Connected.AddDays(30);
        AddMentions(team, 2, mentions + 1, Connected.AddDays(2));
        var top = (mentions + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var busyPass = async () =>
        {
            _harness.Clock.UtcNow = _harness.Clock.UtcNow.AddMinutes(10);
            for (var user = 0; user < privateChats; user++)
            {
                var chat = chats[user];
                chat.Messages.Add(new FakeTelegramMessage(chat.TopId + 1, _harness.Clock.UtcNow.AddSeconds(-user), 10_000 + user, "still busy"));
            }

            await _harness.PassAsync();
        };

        var passes = 0;
        while (_harness.CursorOf("s4000")!.LastTs == "1" && passes < MaxPassesWatched)
        {
            await busyPass();
            passes++;
        }

        var passesToDeliver = passes;
        while (_harness.CursorOf("s4000")!.LastTs != top && passesToDeliver < MaxPassesWatched)
        {
            await busyPass();
            passesToDeliver++;
        }

        TestContext.Out.WriteLine($"passes until the search completed: {passes}; until every mention was delivered: {passesToDeliver}");
        passes.ShouldBe(passesToComplete);
        passesToDeliver.ShouldBe(passesToDeliverAll);
        _harness.Delivered.Count(message => message.ExternalId.StartsWith("s4000:", StringComparison.Ordinal)).ShouldBe(mentions + 1);
        _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc.ShouldBe(watermark);
        await DrainAsync();
        _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc.ShouldBe(_harness.Clock.UtcNow);
        _harness.Delivered.Count(message => message.ExternalId.StartsWith("s4000:", StringComparison.Ordinal)).ShouldBe(mentions + 1);
        ShouldHaveNoDuplicate();
    }

    [Test]
    public async Task A_group_in_the_middle_of_a_long_search_leaves_calls_for_the_next_chat()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        AddMentions(team, 1, 1, Connected.AddMinutes(1));
        var anna = AddChat(2000, "Anna", 1, 1, minutesAfterConnecting: 2);
        await _harness.PassAsync();
        AddMentions(team, 2, PiledUpMentions + 1, Connected.AddMinutes(10));
        anna.Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(5), 2000, "are you there?"));

        var result = await _harness.PassAsync();

        result.Messages.ShouldContain(message => message.ExternalId == "u2000:2");
    }

    [Test]
    public async Task Stored_messages_in_front_of_a_cursor_take_no_place_in_a_pass()
    {
        AddChat(2000, "Anna", 1, 100);
        _harness.Known.UnionWith(Enumerable.Range(1, 40).Select(id => $"u2000:{id}"));

        var result = await _harness.PassAsync();

        result.Messages.Select(Id).ShouldBe(Enumerable.Range(41, TelegramDefaults.MaxNewMessagesPerPass));
        _harness.CursorOf("u2000")!.LastTs.ShouldBe("90");
    }

    [Test]
    public async Task A_group_he_left_drops_its_cursor_and_the_pass_goes_on()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        team.Messages.Add(new FakeTelegramMessage(1, Connected.AddMinutes(1), 2002, "@owner", MentionsSelf: true, FoundByMentionSearch: true));
        AddChat(2000, "Anna", 1, 1);
        await _harness.PassAsync();
        team.Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(5), 2002, "@owner again", MentionsSelf: true, FoundByMentionSearch: true));
        team.Gone = true;
        _world.Chats["u2000"].Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(6), 2000, "next"));

        var result = await _harness.PassAsync();

        result.LastError.ShouldBeNull();
        _harness.CursorOf("s4000").ShouldBeNull();
        result.Messages.Select(message => message.ExternalId).ShouldBe(["u2000:2"]);
    }

    [Test]
    public async Task The_watermark_does_not_move_after_an_unfinished_pass()
    {
        for (var user = 0; user < 45; user++)
        {
            AddChat(10_000 + user, $"User {user}", 1, 2, minutesAfterConnecting: 10 + user);
        }

        await _harness.PassAsync();

        _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc.ShouldBeNull();
        await DrainAsync();
        _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc.ShouldNotBeNull();
        _harness.Delivered.Count.ShouldBe(90);
    }

    [Test]
    public async Task The_backlog_budget_holds_across_passes_and_a_full_walk_closes_it()
    {
        for (var user = 0; user < 30; user++)
        {
            AddChat(10_000 + user, $"User {user}", 1, 3, minutesAfterConnecting: -60 * 24 * 2 + user);
        }

        await DrainAsync();

        _harness.Delivered.Count(message => message.IsChatBacklog).ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _harness.Account.ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        ChatBacklog.IsOpen(_harness.Account, _harness.Clock.UtcNow).ShouldBeFalse();

        var small = new TelegramReaderHarness(new FakeTelegram(), Connected);
        var chat = small.World.AddPrivate(2000, "Anna");
        chat.Messages.Add(new FakeTelegramMessage(1, Connected.AddDays(-1), 2000, "one"));
        chat.Messages.Add(new FakeTelegramMessage(2, Connected.AddDays(-1).AddMinutes(1), 2000, "two"));

        var walked = await small.PassAsync();

        walked.BacklogWalked.ShouldBeTrue();
        small.Account.ChatBacklogClosedUtc.ShouldNotBeNull();
        small.Delivered.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_rotated_session_is_kept_and_the_lock_released_when_the_pass_fails()
    {
        AddChat(2000, "Anna", 1, 3);
        _world.SessionAfterConnect = [42, 43];
        _world.FailNext(FakeTelegramConnection.Pinned, new TelegramCallException(TelegramErrorKind.Unreachable));

        var result = await _harness.PassAsync();

        result.LastError.ShouldBe(SourceAccountErrors.TelegramUnreachable);
        _world.OpenConnections.ShouldBe(0);
        _world.DisposeCalls[_harness.Account.Id].ShouldBe(1);
        TelegramStoredSecret.TryParse(_harness.CredentialJson(), out var stored).ShouldBeTrue();
        stored!.Session.ShouldBe(new byte[] { 42, 43 });
        stored.AuthorizationId.ShouldBe(_harness.AuthorizationId);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        using var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, timeout.Token);
    }

    [Test]
    public async Task A_lost_session_stores_no_cursor_and_asks_for_a_new_sign_in()
    {
        var anna = AddChat(2000, "Anna", 1, 3, minutesAfterConnecting: 5);
        var bert = AddChat(2001, "Bert", 1, 2, minutesAfterConnecting: 6);
        await _harness.PassAsync();
        var stored = _harness.Cursors.Select(Snapshot).ToList();
        var deliveredBefore = _harness.Delivered.Count;
        _harness.Clock.UtcNow = _harness.Clock.UtcNow.AddMinutes(30);
        anna.Messages.Add(new FakeTelegramMessage(4, Connected.AddMinutes(40), 2000, "new"));
        bert.Messages.Add(new FakeTelegramMessage(3, Connected.AddMinutes(41), 2001, "new too"));
        _world.FailOn(
            FakeTelegramConnection.History, _world.CallCounts[FakeTelegramConnection.History] + 2,
            new TelegramCallException(TelegramErrorKind.SignInRequired));

        var result = await _harness.PassAsync();

        result.SignInRequired.ShouldBeTrue();
        result.Messages.ShouldBeEmpty();
        _world.Calls.ShouldContain($"{FakeTelegramConnection.History}:u2001");
        result.Cursors.Select(Snapshot).ShouldBe(stored, ignoreOrder: true);
        _harness.Delivered.Count.ShouldBe(deliveredBefore);
    }

    private FakeTelegramChat AddChat(long userId, string name, int firstId, int lastId, int minutesAfterConnecting = 10)
    {
        var chat = _world.AddPrivate(userId, name);
        for (var id = firstId; id <= lastId; id++)
        {
            chat.Messages.Add(new FakeTelegramMessage(id, Connected.AddMinutes(minutesAfterConnecting).AddSeconds(id), userId, $"m{id}"));
        }

        return chat;
    }

    private FakeTelegramChat AddBacklogChat(long userId, string name, int count, DateTime boundary, int newestMinutesBefore)
    {
        var chat = _world.AddPrivate(userId, name);
        for (var id = 1; id <= count; id++)
        {
            chat.Messages.Add(new FakeTelegramMessage(id, boundary.AddMinutes(-newestMinutesBefore - (count - id)), userId, "before"));
        }

        return chat;
    }

    private async Task<FakeTelegramChat> MentionGroupWithCursorAsync(long groupId)
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, groupId, "Team");
        _world.AddUser(2002, "Cora");
        AddMentions(team, 1, 1, Connected.AddMinutes(1));
        await _harness.PassAsync();
        _harness.CursorOf($"s{groupId}")!.LastTs.ShouldBe("1");
        return team;
    }

    private static void AddMentions(FakeTelegramChat group, int firstId, int lastId, DateTime startUtc)
    {
        for (var id = firstId; id <= lastId; id++)
        {
            group.Messages.Add(new FakeTelegramMessage(
                id, startUtc.AddMilliseconds(id), 2002, "@owner", MentionsSelf: true, FoundByMentionSearch: true));
        }
    }

    private async Task DrainAsync(int maxPasses = 20)
    {
        for (var pass = 0; pass < maxPasses; pass++)
        {
            var before = _harness.Delivered.Count;
            await _harness.PassAsync();
            if (_harness.Delivered.Count == before && _harness.Cursors.Count > 0)
            {
                return;
            }
        }
    }

    private static FakeTelegramMessage Unmappable(int id, DateTime sentUtc, bool inMentionSearch) =>
        new(id, sentUtc, 0, FoundByMentionSearch: inMentionSearch, Raw: new TL.MessageEmpty { id = id });

    private void ShouldHaveNoDuplicate() =>
        _harness.Returned.Select(message => message.ExternalId).Distinct(StringComparer.Ordinal).Count().ShouldBe(_harness.Returned.Count);

    private static string Snapshot(ChatCursor cursor) =>
        string.Join(
            '|', cursor.Id, cursor.CursorKind, cursor.ConversationId, cursor.ConversationLabel, cursor.LastTs,
            cursor.LastActivityUtc?.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            cursor.LastPolledUtc?.ToString("O", System.Globalization.CultureInfo.InvariantCulture));

    private static int Id(SourceMessage message) =>
        int.Parse(message.ExternalId[(message.ExternalId.IndexOf(':') + 1)..], System.Globalization.CultureInfo.InvariantCulture);
}
