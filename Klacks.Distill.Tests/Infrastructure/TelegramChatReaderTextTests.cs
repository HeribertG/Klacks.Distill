// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// What the Telegram reader hands out for an account its owner switched to AI: the capped body, the five previous messages of a
/// direct chat, the replied-to message of a group reply; and that it never does for an account whose stored mode is notify-only, also
/// when that is only seen once the session lock is held; the calls stay within the pass's bounds and a message excluded from AI never
/// becomes context.
/// </summary>
[TestFixture]
public class TelegramChatReaderTextTests
{
    private const int LongTextLength = 5000;
    private const int PreviewTextLength = 400;
    private const int ManyReplies = 8;

    private static readonly DateTime Connected = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    private FakeTelegram _world = null!;
    private TelegramReaderHarness _harness = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new FakeTelegram();
        _harness = new TelegramReaderHarness(_world, Connected);
        SwitchOn(_harness);
    }

    [Test]
    public async Task A_distill_account_gets_the_body_and_the_five_previous_messages_of_the_chat_as_context()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        for (var id = 1; id <= 7; id++)
        {
            anna.Messages.Add(id % 2 == 0 ? Own(id, "own " + id) : Msg(id, 2000, "text " + id));
        }

        var result = await _harness.PassAsync();

        result.ReadMode.ShouldBe(SourceProcessingMode.Distill);
        _world.Requests.Single().ReadMode.ShouldBe(NotificationReadMode.Text);
        var last = result.Messages.Single(message => message.ExternalId == "u2000:7");
        last.BodyText.ShouldBe("text 7");
        last.ChatContext.ShouldBe(ChatContext.DirectMessage);
        last.Context!.Select(line => line.ExternalId).ShouldBe(["u2000:2", "u2000:3", "u2000:4", "u2000:5", "u2000:6"]);
        last.Context[0].SenderName.ShouldBe("Owner");
        last.Context[0].Text.ShouldBe("own 2");
        last.Context[1].SenderName.ShouldBe("Anna");
        last.Context.Select(line => line.IsFromBot).ShouldAllBe(isBot => !isBot);
        _world.Calls.ShouldNotContain(call => call.StartsWith(FakeTelegramConnection.HistoryUpTo, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_new_message_after_the_cursor_gets_its_context_by_one_extra_call_of_the_pass()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        for (var id = 1; id <= 6; id++)
        {
            anna.Messages.Add(id % 2 == 0 ? Own(id, "own " + id) : Msg(id, 2000, "text " + id));
        }

        await _harness.PassAsync();
        anna.Messages.Add(Msg(7, 2000, "new text"));
        _world.Calls.Clear();

        var result = await _harness.PassAsync();

        var message = result.Messages.Single();
        message.ExternalId.ShouldBe("u2000:7");
        message.Context!.Select(line => line.ExternalId).ShouldBe(["u2000:2", "u2000:3", "u2000:4", "u2000:5", "u2000:6"]);
        _world.CallCount(FakeTelegramConnection.HistoryUpTo).ShouldBe(1);
        PacedCalls().ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPacedCallsPerPass);
    }

    [Test]
    public async Task A_notify_only_account_hands_out_the_preview_only_and_makes_no_context_call()
    {
        _harness.Account.ProcessingMode = SourceProcessingMode.NotifyOnly;
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 2000, "text 1"));
        anna.Messages.Add(Msg(2, 2000, new string('y', PreviewTextLength)));

        var result = await _harness.PassAsync();

        result.ReadMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        _world.Requests.Single().ReadMode.ShouldBe(NotificationReadMode.Preview);
        result.Messages.ShouldAllBe(message => message.Context == null || message.Context.Count == 0);
        result.Messages[1].BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        _world.Calls.ShouldNotContain(call => call.StartsWith(FakeTelegramConnection.HistoryUpTo, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_notify_only_mode_handed_over_wins_over_a_stored_distill_account()
    {
        _harness.Mode = SourceProcessingMode.NotifyOnly;
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 2000, new string('y', PreviewTextLength)));

        var result = await _harness.PassAsync();

        result.ReadMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        _world.Requests.Single().ReadMode.ShouldBe(NotificationReadMode.Preview);
        result.Messages.Single().BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
    }

    [Test]
    public async Task An_account_switched_to_notify_only_while_the_pass_waited_for_the_lock_gets_no_text_and_no_context()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(Msg(1, 2000, "text 1"));
        anna.Messages.Add(Msg(2, 2000, new string('y', PreviewTextLength)));
        var lease = await _harness.SessionLock.AcquireAsync(_harness.Account.Id, CancellationToken.None);

        var pass = _harness.PassAsync();
        (await _harness.Accounts.SaveProcessingModeAsync(
            _harness.Account.Id, SourceProcessingMode.NotifyOnly, notifyPreviewEnabled: true, includeBotMessages: true, CancellationToken.None))
            .ShouldBeTrue();
        _harness.Account.ProcessingMode = SourceProcessingMode.Distill;
        lease.Dispose();
        var result = await pass;

        result.ReadMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        _world.Requests.Single().ReadMode.ShouldBe(NotificationReadMode.Preview);
        result.Messages[1].BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        result.Messages.ShouldAllBe(message => message.Context == null || message.Context.Count == 0);
        _world.Calls.ShouldNotContain(call => call.StartsWith(FakeTelegramConnection.HistoryUpTo, StringComparison.Ordinal));
    }

    [Test]
    public async Task The_body_is_cut_to_the_cap()
    {
        _world.AddPrivate(2000, "Anna").Messages.Add(Msg(1, 2000, new string('x', LongTextLength)));

        var result = await _harness.PassAsync();

        result.Messages.Single().BodyText.Length.ShouldBe(TelegramDefaults.MaxBodyChars);
    }

    [Test]
    public async Task A_message_excluded_from_ai_is_never_a_context_line()
    {
        var anna = _world.AddPrivate(2000, "Anna");
        for (var id = 1; id <= 7; id++)
        {
            anna.Messages.Add(Msg(id, 2000, "text " + id));
        }

        _harness.AiExcluded.Add("u2000:3");

        var result = await _harness.PassAsync();

        var context = result.Messages.Single(message => message.ExternalId == "u2000:7").Context!;
        context.Select(line => line.ExternalId).ShouldBe(["u2000:1", "u2000:2", "u2000:4", "u2000:5", "u2000:6"]);
        context.ShouldAllBe(line => !line.Text.Contains("text 3", StringComparison.Ordinal));
    }

    [Test]
    public async Task No_context_line_is_older_than_the_retention_floor()
    {
        var clock = Connected.AddDays(PipelineDefaults.NoteRetentionDays + 10);
        _harness.Clock.UtcNow = clock;
        var floor = clock.AddDays(-PipelineDefaults.NoteRetentionDays);
        var anna = _world.AddPrivate(2000, "Anna");
        for (var id = 1; id <= 4; id++)
        {
            anna.Messages.Add(new FakeTelegramMessage(id, floor.AddDays(-1).AddMinutes(id), 2000, "old " + id));
        }

        anna.Messages.Add(new FakeTelegramMessage(5, floor.AddHours(1), FakeTelegram.SelfUserId, "recent own 5", Outgoing: true));
        anna.Messages.Add(new FakeTelegramMessage(6, floor.AddHours(2), FakeTelegram.SelfUserId, "recent own 6", Outgoing: true));
        anna.Messages.Add(new FakeTelegramMessage(7, clock.AddHours(-1), 2000, "new text"));

        var result = await _harness.PassAsync();

        var message = result.Messages.Single();
        message.ExternalId.ShouldBe("u2000:7");
        message.Context!.Select(line => line.ExternalId).ShouldBe(["u2000:5", "u2000:6"]);
    }

    [Test]
    public async Task A_group_reply_gets_the_replied_to_message_as_context_by_one_call_and_a_mention_gets_none()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        team.Messages.Add(Msg(2, FakeTelegram.SelfUserId, "my question", outgoing: true));
        team.Messages.Add(Msg(5, 2002, "my answer") with { IsReply = true, ReplyToId = 2, FoundByMentionSearch = true });
        team.Messages.Add(Msg(6, 2002, "@owner look") with { MentionsSelf = true, FoundByMentionSearch = true });

        var result = await _harness.PassAsync();

        var reply = result.Messages.Single(message => message.ExternalId == "s4000:5");
        reply.ChatContext.ShouldBe(ChatContext.Reply);
        reply.BodyText.ShouldBe("my answer");
        reply.Context!.Single().ExternalId.ShouldBe("s4000:2");
        reply.Context.Single().Text.ShouldBe("my question");
        reply.Context.Single().SenderName.ShouldBe("Owner");
        result.Messages.Single(message => message.ExternalId == "s4000:6").Context.ShouldBeNull();
        _world.CallCount(FakeTelegramConnection.HistoryUpTo).ShouldBe(1);
    }

    [Test]
    public async Task A_replied_to_message_of_a_bot_is_no_context_while_the_account_reads_no_bots()
    {
        _harness.Account.IncludeBotMessages = false;
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        _world.AddUser(2100, "Ada Bot", isBot: true);
        team.Messages.Add(Msg(2, 2100, "bot says"));
        team.Messages.Add(Msg(5, 2002, "my answer") with { IsReply = true, ReplyToId = 2, FoundByMentionSearch = true });

        var result = await _harness.PassAsync();

        result.Messages.Single().Context.ShouldBeEmpty();
    }

    [Test]
    public async Task A_replied_to_message_excluded_from_ai_is_no_context()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        team.Messages.Add(Msg(2, FakeTelegram.SelfUserId, "my question", outgoing: true));
        team.Messages.Add(Msg(5, 2002, "my answer") with { IsReply = true, ReplyToId = 2, FoundByMentionSearch = true });
        _harness.AiExcluded.Add("s4000:2");

        var result = await _harness.PassAsync();

        result.Messages.Single().Context.ShouldBeEmpty();
    }

    [Test]
    public async Task The_reads_of_replied_to_messages_are_capped_per_group_and_the_pass_stays_within_its_call_bound()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        team.Messages.Add(Msg(1, FakeTelegram.SelfUserId, "my question", outgoing: true));
        for (var id = 2; id < 2 + ManyReplies; id++)
        {
            team.Messages.Add(Msg(id, 2002, "answer " + id) with { IsReply = true, ReplyToId = 1, FoundByMentionSearch = true });
        }

        var result = await _harness.PassAsync();

        result.Messages.Count.ShouldBe(ManyReplies);
        _world.CallCount(FakeTelegramConnection.HistoryUpTo).ShouldBe(TelegramDefaults.MaxReplyContextCallsPerGroupPerPass);
        result.Messages.Count(message => message.Context is { Count: > 0 }).ShouldBe(TelegramDefaults.MaxReplyContextCallsPerGroupPerPass);
        PacedCalls().ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPacedCallsPerPass);
    }

    [Test]
    public async Task The_calls_of_a_pass_over_many_chats_stay_within_the_bound_when_every_chat_asks_for_its_context()
    {
        for (var user = 0; user < TelegramDefaults.MaxPeerCallsPerPass * 2; user++)
        {
            var chat = _world.AddPrivate(10_000 + user, $"User {user}");
            chat.Messages.Add(Msg(1, 10_000 + user, "first"));
            chat.Messages.Add(Msg(2, 10_000 + user, "second"));
        }

        var first = await _harness.PassAsync();
        foreach (var chat in _world.Chats.Values)
        {
            chat.Messages.Add(Msg(3, chat.Peer.Id, "third"));
        }

        _world.Calls.Clear();
        var second = await _harness.PassAsync();

        PacedCalls().ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPacedCallsPerPass);
        _world.CallCount(FakeTelegramConnection.HistoryUpTo).ShouldBeGreaterThan(0);
        _world.CallCount(FakeTelegramConnection.HistoryUpTo).ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPeerCallsPerPass);
        second.Messages.ShouldNotBeEmpty();
        first.Messages.ShouldNotBeEmpty();
    }

    private static void SwitchOn(TelegramReaderHarness harness)
    {
        harness.Account.ProcessingMode = SourceProcessingMode.Distill;
        harness.Mode = SourceProcessingMode.Distill;
    }

    private int PacedCalls() =>
        _world.Calls.Count(call => !call.StartsWith(FakeTelegramConnection.Connect, StringComparison.Ordinal));

    private static FakeTelegramMessage Own(int id, string text) =>
        new(id, Connected.AddMinutes(id), FakeTelegram.SelfUserId, text, Outgoing: true);

    private static FakeTelegramMessage Msg(int id, long sender, string text, bool outgoing = false) =>
        new(id, Connected.AddMinutes(id), sender, text, Outgoing: outgoing);
}
