// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mail;
using MailKit;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ImapReadStateReaderTests
{
    private const long Validity = 7;
    private const long OtherValidity = 8;

    private static readonly DateTime Received = new(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public void The_fetch_asks_for_the_uid_and_the_flags_and_nothing_else()
    {
        ImapReadStateReader.FlagsOnly.Items.ShouldBe(MessageSummaryItems.UniqueId | MessageSummaryItems.Flags);
    }

    [Test]
    public async Task One_fetch_asks_for_the_notes_to_check_and_the_new_messages_together()
    {
        var asked = new List<IReadOnlyList<long>>();

        var result = await ImapReadStateReader.ReadAsync(
            new MailReadStateRequest(Validity, [3, 5]), Validity, [20, 21],
            Answering(asked, new ImapFlagAnswer(3, MessageFlags.Seen), new ImapFlagAnswer(20, MessageFlags.None), new ImapFlagAnswer(21, MessageFlags.Seen)),
            CancellationToken.None);

        asked.Count.ShouldBe(1);
        asked[0].ShouldBe([3, 5, 20, 21], ignoreOrder: true);
        result.Checked.ShouldBe(new Dictionary<long, SourceReadState> { [3] = SourceReadState.Read, [5] = SourceReadState.Gone });
        result.Captured.ShouldBe(new Dictionary<long, SourceReadState> { [20] = SourceReadState.Unread, [21] = SourceReadState.Read });
        result.ErrorType.ShouldBeNull();
        result.ConnectionLost.ShouldBeFalse();
    }

    [Test]
    public async Task After_a_uid_validity_change_the_stored_uids_are_not_asked_for()
    {
        var asked = new List<IReadOnlyList<long>>();

        var result = await ImapReadStateReader.ReadAsync(
            new MailReadStateRequest(Validity, [3, 5]), OtherValidity, [20],
            Answering(asked, new ImapFlagAnswer(20, MessageFlags.Seen)), CancellationToken.None);

        asked.Single().ShouldBe([20]);
        result.Checked.ShouldBeEmpty();
        result.Captured.ShouldBe(new Dictionary<long, SourceReadState> { [20] = SourceReadState.Read });
    }

    [Test]
    public async Task Nothing_to_ask_sends_no_command()
    {
        var asked = new List<IReadOnlyList<long>>();

        var result = await ImapReadStateReader.ReadAsync(
            new MailReadStateRequest(null, []), Validity, [], Answering(asked), CancellationToken.None);

        asked.ShouldBeEmpty();
        result.Checked.ShouldBeEmpty();
        result.Captured.ShouldBeEmpty();
    }

    [Test]
    public async Task A_failed_fetch_gives_no_state_names_the_error_type_and_says_whether_the_connection_is_lost()
    {
        var lost = await ImapReadStateReader.ReadAsync(
            new MailReadStateRequest(Validity, [3]), Validity, [20], (_, _) => throw new IOException("reset"), CancellationToken.None);
        var refused = await ImapReadStateReader.ReadAsync(
            new MailReadStateRequest(Validity, [3]), Validity, [20], (_, _) => throw new InvalidOperationException("refused"), CancellationToken.None);

        lost.Checked.ShouldBeEmpty();
        lost.Captured.ShouldBeEmpty();
        lost.ErrorType.ShouldBe(nameof(IOException));
        lost.ConnectionLost.ShouldBeTrue();
        refused.Checked.ShouldBeEmpty();
        refused.ErrorType.ShouldBe(nameof(InvalidOperationException));
        refused.ConnectionLost.ShouldBeFalse();
    }

    [Test]
    public async Task A_cancellation_the_pass_did_not_ask_for_counts_as_a_lost_connection()
    {
        var result = await ImapReadStateReader.ReadAsync(
            new MailReadStateRequest(Validity, [3]), Validity, [20],
            (_, _) => Task.FromException<IReadOnlyList<ImapFlagAnswer>>(new OperationCanceledException("internal timeout")),
            CancellationToken.None);

        result.Checked.ShouldBeEmpty();
        result.Captured.ShouldBeEmpty();
        result.ErrorType.ShouldBe(nameof(OperationCanceledException));
        result.ConnectionLost.ShouldBeTrue();
    }

    [Test]
    public async Task A_cancelled_pass_is_not_swallowed()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => ImapReadStateReader.ReadAsync(
            new MailReadStateRequest(Validity, [3]), Validity, [],
            (_, token) => Task.FromException<IReadOnlyList<ImapFlagAnswer>>(new OperationCanceledException(token)), cancelled.Token));
    }

    [Test]
    public void The_new_messages_carry_their_state_and_a_message_without_one_stays_unknown()
    {
        IReadOnlyList<SourceMessage> messages = [Message(20), Message(21)];

        var marked = ImapReadStateReader.WithCaptureStates(messages, new Dictionary<long, SourceReadState> { [20] = SourceReadState.Read });

        marked.Select(message => message.ReadStateAtCapture).ShouldBe([SourceReadState.Read, SourceReadState.Unknown]);
        marked.Select(message => message.Uid).ShouldBe([20L, 21L]);
    }

    private static Func<IReadOnlyList<long>, CancellationToken, Task<IReadOnlyList<ImapFlagAnswer>>> Answering(
        List<IReadOnlyList<long>> asked, params ImapFlagAnswer[] answers) =>
        (uids, _) =>
        {
            asked.Add(uids);
            return Task.FromResult<IReadOnlyList<ImapFlagAnswer>>(answers.Where(answer => uids.Contains(answer.Uid)).ToList());
        };

    private static SourceMessage Message(long uid) => new(
        uid, $"{Validity}:{uid}", "Anna", "anna@example.org", "Subject", Received, "Body", false, MessagePlatform.Mail);
}
