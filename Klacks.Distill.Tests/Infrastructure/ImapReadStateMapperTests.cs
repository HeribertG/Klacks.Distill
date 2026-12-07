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

        var marked = ImapReadStateMapper.ApplyCaptured(messages, new Dictionary<long, SourceReadState> { [20] = SourceReadState.Read });

        marked.Select(message => message.ReadStateAtCapture).ShouldBe([SourceReadState.Read, SourceReadState.Unknown]);
        marked.Select(message => message.Uid).ShouldBe([20L, 21L]);
    }

    private static SourceMessage Message(long uid) => new(
        uid, $"{Validity}:{uid}", "Anna", "anna@example.org", "Subject", Received, "Body", false, MessagePlatform.Mail);
}
