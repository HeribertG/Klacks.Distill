// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mail;
using MailKit;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ImapReadStateMapperTests
{
    private const long Validity = 7;
    private const string ForwardedKeyword = "$Forwarded";

    private static readonly DateTime Received = new(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_checked_mail_with_the_seen_flag_is_read_and_one_without_it_is_unread()
    {
        var states = ImapReadStateMapper.Checked(
            [10, 11],
            [new ImapFlagAnswer(10, MessageFlags.Seen | MessageFlags.Answered), new ImapFlagAnswer(11, MessageFlags.Flagged)]);

        states.ShouldBe(new Dictionary<long, SourceReadState> { [10] = SourceReadState.Read, [11] = SourceReadState.Unread });
    }

    [Test]
    public void A_checked_mail_missing_from_the_answer_is_gone()
    {
        var states = ImapReadStateMapper.Checked([10, 12], [new ImapFlagAnswer(10, MessageFlags.None)]);

        states.ShouldBe(new Dictionary<long, SourceReadState> { [10] = SourceReadState.Unread, [12] = SourceReadState.Gone });
    }

    [Test]
    public void A_checked_mail_marked_deleted_is_gone_whether_it_was_read_or_not()
    {
        var states = ImapReadStateMapper.Checked(
            [10, 11],
            [new ImapFlagAnswer(10, MessageFlags.Deleted), new ImapFlagAnswer(11, MessageFlags.Seen | MessageFlags.Deleted)]);

        states.ShouldBe(new Dictionary<long, SourceReadState> { [10] = SourceReadState.Gone, [11] = SourceReadState.Gone });
    }

    [Test]
    public void An_answer_without_flags_gives_no_state_and_is_not_taken_for_gone()
    {
        var states = ImapReadStateMapper.Checked([10], [new ImapFlagAnswer(10, null)]);

        states.ShouldBeEmpty();
    }

    [Test]
    public void Two_answers_for_one_uid_use_the_one_that_carries_flags()
    {
        var states = ImapReadStateMapper.Checked([10], [new ImapFlagAnswer(10, null), new ImapFlagAnswer(10, MessageFlags.Seen)]);

        states.ShouldBe(new Dictionary<long, SourceReadState> { [10] = SourceReadState.Read });
    }

    [Test]
    public void A_new_mail_gets_its_state_but_is_never_gone_when_the_answer_misses_it()
    {
        var states = ImapReadStateMapper.Captured(
            [20, 21, 22],
            [new ImapFlagAnswer(20, MessageFlags.Seen), new ImapFlagAnswer(21, MessageFlags.None), new ImapFlagAnswer(10, MessageFlags.Seen)]);

        states.ShouldBe(new Dictionary<long, SourceReadState> { [20] = SourceReadState.Read, [21] = SourceReadState.Unread });
    }

    [Test]
    public void A_new_mail_already_marked_deleted_is_captured_as_gone_whether_it_was_read_or_not()
    {
        var states = ImapReadStateMapper.Captured(
            [20, 21],
            [new ImapFlagAnswer(20, MessageFlags.Deleted), new ImapFlagAnswer(21, MessageFlags.Seen | MessageFlags.Deleted)]);

        states.ShouldBe(new Dictionary<long, SourceReadState> { [20] = SourceReadState.Gone, [21] = SourceReadState.Gone });
    }

    [Test]
    public void Read_and_gone_stay_two_different_states()
    {
        var states = ImapReadStateMapper.Checked([10, 11], [new ImapFlagAnswer(10, MessageFlags.Seen)]);

        states[10].ShouldBe(SourceReadState.Read);
        states[11].ShouldBe(SourceReadState.Gone);
        states[10].ShouldNotBe(states[11]);
    }

    [Test]
    public void The_new_messages_carry_their_state_and_a_message_without_one_stays_unknown()
    {
        IReadOnlyList<SourceMessage> messages = [Message(20), Message(21)];

        var marked = ImapReadStateMapper.ApplyCaptured(
            messages, new Dictionary<long, SourceReadState> { [20] = SourceReadState.Read }, new Dictionary<long, bool> { [20] = true });

        marked.Select(message => message.ReadStateAtCapture).ShouldBe([SourceReadState.Read, SourceReadState.Unknown]);
        marked.Select(message => message.AnsweredAtCapture).ShouldBe([true, false]);
        marked.Select(message => message.Uid).ShouldBe([20L, 21L]);
    }

    [Test]
    public void Only_the_answered_system_flag_counts_as_answered_and_a_uid_without_flags_or_missing_has_no_entry()
    {
        var answered = ImapReadStateMapper.Answered(
            [10, 11, 12, 13, 14],
            [
                new ImapFlagAnswer(10, MessageFlags.Seen | MessageFlags.Answered),
                new ImapFlagAnswer(11, MessageFlags.Seen | MessageFlags.Flagged),
                new ImapFlagAnswer(12, MessageFlags.Answered),
                new ImapFlagAnswer(13, null),
            ]);

        answered.ShouldBe(new Dictionary<long, bool> { [10] = true, [11] = false, [12] = true }, ignoreOrder: true);
    }

    [Test]
    public void A_forwarded_keyword_is_not_answered_because_the_answer_line_takes_the_system_flags_only()
    {
        var forwarded = new MessageSummary(0)
        {
            UniqueId = new UniqueId(30), Flags = MessageFlags.Seen, Keywords = new HashSet<string> { ForwardedKeyword },
        };
        var replied = new MessageSummary(1) { UniqueId = new UniqueId(31), Flags = MessageFlags.Seen | MessageFlags.Answered };

        var answered = ImapReadStateMapper.Answered([30, 31], [ImapFlagAnswer.Of(forwarded), ImapFlagAnswer.Of(replied)]);

        ImapFlagAnswer.Of(forwarded).ShouldBe(new ImapFlagAnswer(30, MessageFlags.Seen));
        answered.ShouldBe(new Dictionary<long, bool> { [30] = false, [31] = true }, ignoreOrder: true);
    }

    private static SourceMessage Message(long uid) => new(
        uid, $"{Validity}:{uid}", "Anna", "anna@example.org", "Subject", Received, "Body", false, MessagePlatform.Mail);
}
