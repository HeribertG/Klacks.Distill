// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// What the Telegram reader notes and what it never notes (owner decision 3), the first pass, forward reading, groups, previews, names,
/// the scan of the chat list, the exclusive use of the session and the account as it is stored once the session lock is held.
/// </summary>
[TestFixture]
public class TelegramChatReaderTests
{
    private const int ForumTopicTopId = 900;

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
    public async Task Only_private_messages_to_him_and_mentions_and_replies_in_groups_are_noted()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 10, 2000, "hallo"));
        anna.Messages.Add(Msg(2, 11, FakeTelegram.SelfUserId, "own") with { Outgoing = true });
        anna.Messages.Add(Msg(3, 12, 2000) with { IsService = true });
        var saved = _world.AddPrivate(FakeTelegram.SelfUserId, "Owner");
        saved.Messages.Add(Msg(4, 13, FakeTelegram.SelfUserId, "note to self"));
        var service = _world.AddPrivate(TelegramDefaults.ServiceAccountUserId, "Telegram");
        service.Messages.Add(Msg(5, 14, TelegramDefaults.ServiceAccountUserId, "Login code 12345"));
        var news = _world.AddGroup(TelegramPeerKind.Channel, 3000, "News");
        news.Messages.Add(Msg(6, 15, 3001, "post"));
        var archived = _world.AddPrivate(2001, "Bert");
        archived.FolderId = TelegramDefaults.ArchiveFolderId;
        archived.Messages.Add(Msg(7, 16, 2001, "archived"));
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        team.Messages.Add(Msg(8, 17, 2002, "chatter"));
        team.Messages.Add(Msg(9, 18, 2002, "@owner look") with { MentionsSelf = true, FoundByMentionSearch = true });
        team.Messages.Add(Msg(10, 19, 2002, "yes") with { IsReply = true, FoundByMentionSearch = true });

        var result = await _harness.PassAsync();

        result.Messages.Select(message => (message.ExternalId, message.ChatContext)).ShouldBe(
        [
            ("u2000:1", ChatContext.DirectMessage),
            ("s4000:9", ChatContext.Mention),
            ("s4000:10", ChatContext.Reply),
        ]);
        result.Messages.ShouldAllBe(message => message.Platform == MessagePlatform.Telegram);
        result.Messages[0].SenderAddress.ShouldBe("u2000");
        result.Messages[0].Subject.ShouldBe("Anna");
        result.Messages[1].Subject.ShouldBe("Team");
        result.Messages[1].SenderName.ShouldBe("Cora");
        _world.Calls.ShouldNotContain(call => call.Contains("c3000", StringComparison.Ordinal) || call.Contains("u2001", StringComparison.Ordinal)
            || call.Contains("u777000", StringComparison.Ordinal) || call.Contains("u1000", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_bot_counts_like_a_person_while_the_switch_is_on_and_is_skipped_when_it_is_off()
    {
        var bot = _world.AddPrivate(2100, "Ada Bot", isBot: true);
        bot.Messages.Add(Msg(1, 10, 2100, "your order shipped"));

        var withBots = await _harness.PassAsync();
        withBots.Messages.Single().IsFromBot.ShouldBeTrue();

        var other = new TelegramReaderHarness(_world, Connected);
        other.Account.IncludeBotMessages = false;
        (await other.PassAsync()).Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_bot_mention_in_a_group_is_marked_as_from_a_bot_and_a_person_is_not()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2100, "Ada Bot", isBot: true);
        _world.AddUser(2002, "Cora");
        team.Messages.Add(Msg(1, 10, 2100, "@owner build failed") with { MentionsSelf = true, FoundByMentionSearch = true });
        team.Messages.Add(Msg(2, 11, 2002, "@owner look") with { MentionsSelf = true, FoundByMentionSearch = true });

        var result = await _harness.PassAsync();

        result.Messages.Select(message => (message.ExternalId, message.IsFromBot)).ShouldBe([("s4000:1", true), ("s4000:2", false)]);
    }

    [Test]
    public async Task With_the_preview_off_no_text_leaves_the_reader()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "secret text marker-77aa"));
        _harness.Account.NotifyPreviewEnabled = false;

        var result = await _harness.PassAsync();

        result.Messages.Single().BodyText.ShouldBeEmpty();
        _world.Requests.Single().WithPreview.ShouldBeFalse();
    }

    [Test]
    public async Task A_long_text_reaches_the_pass_only_as_its_preview()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, new string('y', 4000)));

        (await _harness.PassAsync()).Messages.Single().BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
    }

    [Test]
    public async Task A_first_pass_starts_every_chat_at_the_window_and_takes_the_newest_backlog_messages_first()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, -60 * 24 * 10, 2000, "eleven days before"));
        for (var id = 2; id <= 61; id++)
        {
            anna.Messages.Add(Msg(id, -60 * 24 * 3 + id, 2000, "backlog"));
        }

        anna.Messages.Add(Msg(62, 30, 2000, "after connecting"));

        var first = await _harness.PassAsync();

        first.Messages.Count.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        first.Messages.ShouldAllBe(message => message.IsChatBacklog);
        first.Messages.ShouldNotContain(message => message.ExternalId == "u2000:1");
        first.Messages.ShouldNotContain(message => message.ExternalId == "u2000:11");
        first.Messages.ShouldContain(message => message.ExternalId == "u2000:61");
        first.SkippedFirstRun.ShouldBe(0);
        _world.CallCount(FakeTelegramConnection.Backlog).ShouldBe(1);
        _world.Fetched.ShouldNotContain(fetch => fetch.Id <= 11);

        var second = await _harness.PassAsync();

        second.Messages.Select(message => message.ExternalId).ShouldBe(["u2000:62"]);
        second.Messages.Single().IsChatBacklog.ShouldBeFalse();
    }

    [Test]
    public async Task A_message_sent_in_the_boundary_second_is_a_later_message_and_is_noted_without_backlog_budget()
    {
        var boundary = ChatBacklog.BoundaryFor(Connected);
        _harness.Account.ChatBacklogTaken = SlackDefaults.FirstRunBacklogMessages;
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(new FakeTelegramMessage(1, boundary.AddSeconds(-1), 2000, "just before"));
        anna.Messages.Add(new FakeTelegramMessage(2, boundary, 2000, "in the boundary second"));

        var result = await _harness.PassAsync();

        result.Messages.Select(message => (message.ExternalId, message.IsChatBacklog)).ShouldBe([("u2000:2", false)]);
    }

    [Test]
    public async Task A_first_read_slot_dated_after_the_boundary_is_left_to_the_forward_walk_and_never_lost()
    {
        const int overreachSeconds = 60;
        var boundary = ChatBacklog.BoundaryFor(Connected);
        _world.BacklogOverreachSeconds = overreachSeconds;
        var anna = _world.AddPrivate(2000, "Anna");
        var bert = _world.AddPrivate(2001, "Bert");
        for (var id = 1; id <= SlackDefaults.FirstRunBacklogMessages; id++)
        {
            anna.Messages.Add(Msg(id, -60 * 24 * 3 + id, 2000, "anna backlog"));
            bert.Messages.Add(Msg(id, -60 * 24 * 3 + id, 2001, "bert backlog"));
        }

        var lateId = SlackDefaults.FirstRunBacklogMessages + 1;
        anna.Messages.Add(new FakeTelegramMessage(lateId, boundary.AddSeconds(overreachSeconds / 2), 2000, "after the boundary"));

        await _harness.PassAsync();
        await _harness.PassAsync();

        _harness.Delivered.Count(message => message.ExternalId == $"u2000:{lateId}").ShouldBe(1);
        _harness.Delivered.Single(message => message.ExternalId == $"u2000:{lateId}").IsChatBacklog.ShouldBeFalse();
    }

    [Test]
    public async Task A_first_read_that_returns_only_a_slot_after_the_boundary_starts_just_below_it_and_never_crawls_the_old_history()
    {
        const int overreachSeconds = 60;
        const int oldMessages = 300;
        var boundary = ChatBacklog.BoundaryFor(Connected);
        _world.BacklogOverreachSeconds = overreachSeconds;
        _harness.Account.ChatBacklogTaken = SlackDefaults.FirstRunBacklogMessages;
        var anna = _world.AddPrivate(2000, "Anna");
        for (var id = 1; id <= oldMessages; id++)
        {
            anna.Messages.Add(Msg(id, -60 * 24 * 3 + id, 2000, "old"));
        }

        var lateId = oldMessages + 1;
        anna.Messages.Add(new FakeTelegramMessage(lateId, boundary.AddSeconds(overreachSeconds / 2), 2000, "after the boundary"));

        var result = await _harness.PassAsync();

        result.Messages.Select(message => message.ExternalId).ShouldBe([$"u2000:{lateId}"]);
        _world.Fetched.Where(fetch => fetch.Call == FakeTelegramConnection.History).ShouldAllBe(fetch => fetch.Id == lateId);
    }

    [Test]
    public async Task An_empty_forward_page_moves_the_cursor_to_the_top_message()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(5, 10, 2000, "first"));
        await _harness.PassAsync();
        anna.TopOverride = (9, Connected.AddMinutes(20));

        await _harness.PassAsync();

        _harness.CursorOf("u2000")!.LastTs.ShouldBe("9");
        _world.Calls.Clear();
        await _harness.PassAsync();
        _world.CallCount(FakeTelegramConnection.History).ShouldBe(0);
    }

    [Test]
    public async Task A_group_whose_search_was_complete_jumps_to_its_top_message_and_costs_no_call_next_time()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        team.Messages.Add(Msg(1, 10, 2002, "chatter"));
        team.Messages.Add(Msg(2, 11, 2002, "@owner") with { MentionsSelf = true, FoundByMentionSearch = true });
        team.Messages.Add(Msg(3, 12, 2002, "more chatter"));

        await _harness.PassAsync();
        _harness.CursorOf("s4000")!.LastTs.ShouldBe("3");
        _world.Calls.Clear();

        await _harness.PassAsync();

        _world.CallCount(FakeTelegramConnection.Search).ShouldBe(0);
    }

    [Test]
    public async Task A_message_in_a_forum_topic_that_mentions_him_by_username_is_noted_as_a_mention()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        var sent = Connected.AddMinutes(10);
        var inTopic = new TL.Message
        {
            id = 1,
            date = sent,
            message = "@owner in the topic",
            flags = TL.Message.Flags.mentioned,
            from_id = new TL.PeerUser { user_id = 2002 },
            peer_id = new TL.PeerChannel { channel_id = 4000 },
            entities = [new TL.MessageEntityMention { offset = 0, length = 6 }],
            reply_to = new TL.MessageReplyHeader
            {
                flags = TL.MessageReplyHeader.Flags.forum_topic | TL.MessageReplyHeader.Flags.has_reply_to_msg_id,
                reply_to_msg_id = ForumTopicTopId,
            },
        };
        team.Messages.Add(new FakeTelegramMessage(1, sent, 2002, FoundByMentionSearch: true, Raw: inTopic));

        var noted = (await _harness.PassAsync()).Messages.Single();

        noted.ExternalId.ShouldBe("s4000:1");
        noted.ChatContext.ShouldBe(ChatContext.Mention);
    }

    [Test]
    public async Task A_reply_is_named_only_for_a_result_of_the_mention_search()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "answer") with { IsReply = true });

        (await _harness.PassAsync()).Messages.Single().ChatContext.ShouldBe(ChatContext.DirectMessage);
    }

    [Test]
    public async Task Names_are_cleaned_and_a_sender_without_a_name_is_never_named_by_his_id()
    {
        _world.AddPrivate(2000, "‮Anna\u0007").Messages.Add(Msg(1, 10, 2000, "x"));
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Te​am");
        team.Messages.Add(Msg(2, 11, 9999, "@owner") with { MentionsSelf = true, FoundByMentionSearch = true });

        var result = await _harness.PassAsync();

        var direct = result.Messages.Single(message => message.ExternalId == "u2000:1");
        direct.SenderName.ShouldBe("Anna");
        direct.Subject.ShouldBe("Anna");
        var mention = result.Messages.Single(message => message.ExternalId == "s4000:2");
        mention.Subject.ShouldBe("Team");
        mention.SenderName.ShouldBeEmpty();
        mention.SenderAddress.ShouldBe("u9999");
        _harness.CursorOf("u2000")!.ConversationLabel.ShouldBe("Anna");
    }

    [Test]
    public async Task A_first_full_page_of_channels_only_does_not_end_the_scan()
    {
        for (var channel = 1; channel <= TelegramDefaults.DialogPageSize; channel++)
        {
            _world.AddGroup(TelegramPeerKind.Channel, 5000 + channel, $"News {channel}").Messages.Add(Msg(1, 20 + channel, 7000, "post"));
        }

        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 5, 2000, "below the channels"));

        var result = await _harness.PassAsync();

        result.Messages.Select(message => message.ExternalId).ShouldBe(["u2000:1"]);
        _world.CallCount(FakeTelegramConnection.Dialogs).ShouldBe(2);
        _world.Calls.ShouldNotContain(call => call.Contains(":c", StringComparison.Ordinal));
        _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc.ShouldBe(Connected);
    }

    [Test]
    public async Task A_chat_list_page_ending_with_a_dialog_without_a_date_does_not_end_the_scan()
    {
        for (var channel = 1; channel < TelegramDefaults.DialogPageSize; channel++)
        {
            _world.AddGroup(TelegramPeerKind.Channel, 5000 + channel, $"News {channel}").Messages.Add(Msg(1, 60 + channel, 7000, "post"));
        }

        var cora = _world.AddPrivate(2002, "Cora");
        cora.Messages.Add(Msg(1, 50, 2002, "no date in the list"));
        cora.TopDateMissing = true;
        _world.AddPrivate(2001, "Bert").Messages.Add(Msg(1, 40, 2001, "on the second page"));

        var result = await _harness.PassAsync();

        _world.CallCount(FakeTelegramConnection.Dialogs).ShouldBe(2);
        _world.DialogOffsets.Skip(1).ShouldAllBe(offset => offset != null && offset.DateUtc != DateTime.MinValue);
        result.Messages.Select(message => message.ExternalId).ShouldBe(["u2001:1", "u2002:1"], ignoreOrder: true);
        _world.CallCount($"{FakeTelegramConnection.Backlog}:u2002").ShouldBe(1);
        _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc.ShouldBe(Connected);
    }

    [Test]
    public async Task A_chat_list_page_without_any_dated_dialog_ends_the_scan_incomplete_and_the_watermark_stays()
    {
        for (var channel = 1; channel <= TelegramDefaults.DialogPageSize; channel++)
        {
            var news = _world.AddGroup(TelegramPeerKind.Channel, 5000 + channel, $"News {channel}");
            news.Messages.Add(Msg(1, 20 + channel, 7000, "post"));
            news.TopDateMissing = true;
        }

        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 5, 2000, "below the channels"));

        var result = await _harness.PassAsync();

        result.Messages.ShouldBeEmpty();
        result.LastError.ShouldBe(SourceAccountErrors.TelegramListIncomplete);
        _world.CallCount(FakeTelegramConnection.Dialogs).ShouldBe(1);
        _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_scan_that_cannot_be_continued_still_delivers_what_it_read_and_warns()
    {
        AddPinnedAnnaBehindAnUndatedFullPage();

        var result = await _harness.PassAsync();

        result.Messages.Select(message => message.ExternalId).ShouldBe(["u2000:1"]);
        result.LastError.ShouldBe(SourceAccountErrors.TelegramListIncomplete);
        _harness.CursorOf("u2000")!.LastTs.ShouldBe("1");
    }

    [Test]
    public async Task A_stop_after_an_incomplete_scan_names_the_stop_not_the_warning()
    {
        AddPinnedAnnaBehindAnUndatedFullPage();
        _world.FailNext(FakeTelegramConnection.Backlog, new TelegramCallException(TelegramErrorKind.Unreachable));

        var result = await _harness.PassAsync();

        result.LastError.ShouldBe(SourceAccountErrors.TelegramUnreachable);
    }

    private void AddPinnedAnnaBehindAnUndatedFullPage()
    {
        for (var channel = 1; channel <= TelegramDefaults.DialogPageSize + 1; channel++)
        {
            var news = _world.AddGroup(TelegramPeerKind.Channel, 5000 + channel, $"News {channel}");
            news.Messages.Add(Msg(1, 20 + channel, 7000, "post"));
            news.TopDateMissing = true;
        }

        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 5, 2000, "pinned chat"));
        anna.IsPinned = true;
    }

    [Test]
    public async Task A_new_chat_without_a_date_in_the_chat_list_is_read_and_its_cursor_does_not_start_at_its_top()
    {
        var cora = _world.AddPrivate(2002, "Cora");
        cora.Messages.Add(Msg(1, 50, 2002, "no date in the list"));
        cora.TopDateMissing = true;

        var result = await _harness.PassAsync();

        result.Messages.Select(message => message.ExternalId).ShouldBe(["u2002:1"]);
        _harness.CursorOf("u2002")!.LastTs.ShouldBe("1");
        _harness.Clock.UtcNow = Connected.AddHours(1);
        await _harness.PassAsync();
        _harness.CursorOf("u2002")!.LastActivityUtc.ShouldBe(Connected.AddHours(1));
    }

    [Test]
    public async Task A_chat_list_that_cannot_be_followed_to_its_end_never_counts_as_a_complete_scan()
    {
        for (var channel = 1; channel <= TelegramDefaults.DialogPageSize; channel++)
        {
            _world.AddGroup(TelegramPeerKind.Channel, 5000 + channel, $"News {channel}").Messages.Add(Msg(1, 20 + channel, 7000, "post"));
        }

        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 5, 2000, "below the channels"));
        _world.ChatListWithoutOffsets = true;

        var result = await _harness.PassAsync();

        result.Messages.ShouldBeEmpty();
        result.LastError.ShouldBe(SourceAccountErrors.TelegramListIncomplete);
        _world.CallCount(FakeTelegramConnection.Dialogs).ShouldBe(1);
        _harness.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.DialogList).LastActivityUtc.ShouldBeNull();
    }

    [Test]
    public async Task The_reader_and_the_connection_test_never_hold_the_session_at_the_same_time()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "x"));
        var connectionTest = TelegramAccountSessions.Create(
            _world, _harness.Accounts, _harness.Credentials, _harness.Protector, _harness.SessionLock);
        var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, CancellationToken.None);

        var pass = _harness.PassAsync();
        var test = connectionTest.TestAsync(_harness.Account.Id, CancellationToken.None);
        await Task.Delay(50);
        _world.CallCount(FakeTelegramConnection.Connect).ShouldBe(0);
        lease.Dispose();
        await pass;
        await test;

        _world.CallCount(FakeTelegramConnection.Connect).ShouldBe(2);
        _world.MaxOpenConnections.ShouldBe(1);
    }

    [Test]
    public async Task The_pass_uses_the_session_stored_when_the_lock_is_held_and_hands_that_secret_back()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "x"));
        var renewed = _harness.Protect(TelegramStoredSecret.From(TelegramReaderHarness.ApiHash, [7, 7], Guid.NewGuid()));
        var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, CancellationToken.None);

        var pass = _harness.PassAsync();
        (await _harness.Accounts.SaveRenewedTelegramSessionAsync(
            _harness.Account.Id, _harness.Account.ExternalUserId!, _harness.Account.ProtectedSecret, renewed, CancellationToken.None)).ShouldBeTrue();
        lease.Dispose();
        var result = await pass;

        result.Messages.Count.ShouldBe(1);
        _world.Requests.Single().Session.ShouldBe(new byte[] { 7, 7 });
        result.UsedProtectedSecret.ShouldBe(renewed);
        _harness.Account.ProtectedSecret.ShouldNotBe(renewed);
    }

    [Test]
    public async Task An_account_removed_while_the_pass_waited_is_not_read()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "x"));
        var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, CancellationToken.None);

        var pass = _harness.PassAsync();
        await _harness.Accounts.RemoveAsync(_harness.Account.Id, CancellationToken.None);
        lease.Dispose();
        var result = await pass;

        result.SignInRequired.ShouldBeFalse();
        result.LastError.ShouldBeNull();
        result.Messages.ShouldBeEmpty();
        _world.Requests.ShouldBeEmpty();
        _world.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_disabled_while_the_pass_waited_is_not_read()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "x"));
        var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, CancellationToken.None);

        var pass = _harness.PassAsync();
        var disabled = _harness.Accounts.Read(_harness.Account.Id);
        disabled.IsEnabled = false;
        await _harness.Accounts.AddAsync(disabled, CancellationToken.None);
        lease.Dispose();
        var result = await pass;

        result.SignInRequired.ShouldBeFalse();
        result.LastError.ShouldBeNull();
        result.Messages.ShouldBeEmpty();
        _world.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_flagged_while_the_pass_waited_asks_for_a_new_sign_in_without_a_call()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "x"));
        var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, CancellationToken.None);

        var pass = _harness.PassAsync();
        (await _harness.Accounts.MarkNeedsSignInAsync(_harness.Account.Id, _harness.Account.ProtectedSecret, CancellationToken.None)).ShouldBeTrue();
        lease.Dispose();
        var result = await pass;

        result.SignInRequired.ShouldBeTrue();
        _world.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task Switches_turned_off_while_the_pass_waited_are_obeyed()
    {
        _world.AddPrivate(2100, "Ada Bot", isBot: true).Messages.Add(Msg(1, 10, 2100, "shipped"));
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 11, 2000, "secret text marker-31bd"));
        var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, CancellationToken.None);

        var pass = _harness.PassAsync();
        await _harness.Accounts.SaveProcessingModeAsync(
            _harness.Account.Id, SourceProcessingMode.NotifyOnly, notifyPreviewEnabled: false, includeBotMessages: false, CancellationToken.None);
        lease.Dispose();
        var result = await pass;

        result.Messages.Select(message => message.ExternalId).ShouldBe(["u2000:1"]);
        result.Messages.Single().BodyText.ShouldBeEmpty();
        _world.Requests.Single().WithPreview.ShouldBeFalse();
        _world.Calls.ShouldNotContain(call => call.Contains("u2100", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_flood_gate_closed_while_the_pass_waited_makes_no_call()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "x"));
        var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, CancellationToken.None);

        var pass = _harness.PassAsync();
        _harness.FloodGate.Close(_harness.Account.Id, Connected.AddMinutes(30));
        lease.Dispose();
        var result = await pass;

        result.LastError.ShouldBe(SourceAccountErrors.TelegramFloodWait);
        _world.Requests.ShouldBeEmpty();
        _world.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_session_the_pass_rotated_is_stored_with_its_authorization_id()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "x"));
        _world.SessionAfterConnect = [9, 9];

        var result = await _harness.PassAsync();

        TelegramStoredSecret.TryParse(_harness.CredentialJson(), out var stored).ShouldBeTrue();
        stored!.Session.ShouldBe(new byte[] { 9, 9 });
        stored.AuthorizationId.ShouldBe(_harness.AuthorizationId);
        stored.ApiHash.ShouldBe(TelegramReaderHarness.ApiHash);
        result.UsedProtectedSecret.ShouldBe(_harness.Accounts.Read(_harness.Account.Id).ProtectedSecret);
    }

    [Test]
    public async Task A_session_the_library_saved_at_disposal_is_kept()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 10, 2000, "x"));
        _world.SessionAfterDispose = [5, 5];

        await _harness.PassAsync();

        TelegramStoredSecret.TryParse(_harness.CredentialJson(), out var stored).ShouldBeTrue();
        stored!.Session.ShouldBe(new byte[] { 5, 5 });
        stored.AuthorizationId.ShouldBe(_harness.AuthorizationId);
    }

    [Test]
    public async Task The_time_a_pass_holds_the_session_lock_is_bounded_by_its_call_caps_and_the_pacer()
    {
        var spacing = TimeSpan.FromMilliseconds(TelegramDefaults.MinCallSpacingMilliseconds);
        var time = new SteppingTimeProvider(new DateTimeOffset(Connected));
        _world.Pacer = new TelegramCallPacer(time, spacing);
        TimedTelegramSessionLock? timed = null;
        _harness = new TelegramReaderHarness(_world, Connected, inner => timed = new TimedTelegramSessionLock(inner, time));
        for (var user = 0; user < 600; user++)
        {
            var chat = _world.AddPrivate(10_000 + user, $"User {user}");
            for (var id = 1; id <= 120; id++)
            {
                chat.Messages.Add(Msg(id, 10 + user, 10_000 + user, "m"));
            }
        }

        for (var group = 0; group < 60; group++)
        {
            var chat = _world.AddGroup(TelegramPeerKind.Supergroup, 50_000 + group, $"Group {group}");
            _world.AddUser(60_000 + group, $"Member {group}");
            for (var id = 1; id <= 200; id++)
            {
                chat.Messages.Add(Msg(id, 700 + group, 60_000 + group, "@owner") with { MentionsSelf = true, FoundByMentionSearch = true });
            }
        }

        await _harness.PassAsync();

        var pacedCalls = _world.Calls.Count(call => !call.StartsWith(FakeTelegramConnection.Connect, StringComparison.Ordinal));
        pacedCalls.ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPacedCallsPerPass);
        var held = timed!.HeldFor.Single();
        held.ShouldBe(spacing * (pacedCalls - 1));
        held.ShouldBeLessThan(SlackDefaults.AccountReadTimeLimit);
    }

    [Test]
    public async Task Fetching_a_stored_telegram_message_is_unreachable_and_refused()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => _harness.Reader.FetchStoredAsync(
            _harness.Account, MailboxCredential.AccessToken("{}"), new MessageRef(), new HashSet<string>(), CancellationToken.None));
    }

    private static FakeTelegramMessage Msg(int id, int minutesAfterConnecting, long sender, string text = "") =>
        new(id, Connected.AddMinutes(minutesAfterConnecting), sender, text);
}
