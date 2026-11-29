// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The whole purge over the real repository and the test database: the switch (on by default, off as the emergency brake), the exact
/// 90-day boundary, mail references removed (or bared beyond the position, without their Message-ID), Slack and Telegram references
/// removed once their message is older than the retention floor, done and kept-open notes like any other, waiting references by their
/// own age, other accounts and cursors untouched, a second run that changes nothing, batches with a cap, and a log line with counts
/// only.
/// </summary>
[TestFixture]
public class NotePurgeServiceTests
{
    private const long Validity = 7;
    private const long Position = 1000;

    private static readonly DateTime Written = PurgeSeed.Written;
    private static readonly TimeSpan Retention = TimeSpan.FromDays(PipelineDefaults.NoteRetentionDays);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherAccount = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid TelegramAccount = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid LinkedDeviceAccount = Guid.Parse("55555555-5555-5555-5555-555555555555");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await PurgeSeed.AddMailAccountAsync(MailAccount, Validity, Position);
        await PurgeSeed.AddSlackAccountAsync(SlackAccount);
    }

    [Test]
    public async Task With_the_switch_off_nothing_is_deleted_however_old_the_notes_are()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), Written);

        var result = await RunAsync(Written.AddDays(400), new DistillOptions { NotePurgeEnabled = false });

        result.IsEmpty.ShouldBeTrue();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(1);
        (await PurgeSeed.RefsAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task With_the_default_options_an_expired_note_is_deleted()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), Written);

        var result = await RunAsync(Written.AddDays(91), new DistillOptions());

        result.ShouldBe(new NotePurgeResult(1, 1, 0));
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [TestCase(-3600, false)]
    [TestCase(-1, false)]
    [TestCase(0, true)]
    [TestCase(1, true)]
    public async Task A_note_goes_exactly_when_its_ninety_days_are_over(int secondsAfterTheNinetiethDay, bool goes)
    {
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), Written);

        await RunAsync(Written + Retention + TimeSpan.FromSeconds(secondsAfterTheNinetiethDay));

        (await PurgeSeed.NoteCountAsync()).ShouldBe(goes ? 0 : 1);
    }

    [Test]
    public async Task A_mail_reference_the_position_has_passed_is_removed_with_its_note()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), Written);

        var result = await RunAsync(Written.AddDays(91));

        result.ShouldBe(new NotePurgeResult(1, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_mail_reference_beyond_the_position_is_bared_and_removed_by_a_later_run_once_the_position_has_passed_it()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(2000), Written);

        var first = await RunAsync(Written.AddDays(91));

        first.ShouldBe(new NotePurgeResult(1, 0, 1));
        var bare = (await PurgeSeed.RefsAsync()).Single();
        bare.State.ShouldBe(ProcessingState.Expired);
        PurgeSeed.HoldsNoText(bare).ShouldBeTrue();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);

        await PurgeSeed.SetLastSeenUidAsync(MailAccount, 2000);
        var second = await RunAsync(Written.AddDays(92));

        second.ShouldBe(new NotePurgeResult(0, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_slack_reference_is_removed_with_its_note()
    {
        await PurgeSeed.AddNoteAsync(SlackAccount, PurgeSeed.ChatId, Written, ChatContext.DirectMessage, MessagePlatform.Slack);

        var result = await RunAsync(Written.AddDays(91));

        result.ShouldBe(new NotePurgeResult(1, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_telegram_reference_is_removed_with_its_note()
    {
        await PurgeSeed.AddTelegramAccountAsync(TelegramAccount);
        await PurgeSeed.AddNoteAsync(
            TelegramAccount, TelegramMessageId.Build(TelegramMessageId.PeerKey(TelegramPeerKind.User, 2000), 1), Written,
            ChatContext.DirectMessage, MessagePlatform.Telegram);

        var result = await RunAsync(Written.AddDays(91));

        result.ShouldBe(new NotePurgeResult(1, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_expired_linked_device_note_and_its_reference_are_both_removed()
    {
        await PurgeSeed.AddLinkedDeviceAccountAsync(LinkedDeviceAccount, SourceKind.WhatsApp);
        await PurgeSeed.AddNoteAsync(
            LinkedDeviceAccount, $"{LinkedDeviceTestData.AnnaKey}:3EB0A1", Written, ChatContext.DirectMessage, MessagePlatform.WhatsApp);

        var result = await RunAsync(Written.AddDays(91));

        result.ShouldBe(new NotePurgeResult(1, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_chat_reference_whose_message_is_not_yet_older_than_the_floor_loses_its_note_on_time_and_goes_later()
    {
        await PurgeSeed.AddNoteAsync(
            SlackAccount, PurgeSeed.ChatId, Written, ChatContext.DirectMessage, MessagePlatform.Slack, receivedUtc: Written.AddDays(2));

        var first = await RunAsync(Written.AddDays(91));

        first.ShouldBe(new NotePurgeResult(1, 0, 0));
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        (await PurgeSeed.RefsAsync()).Single().SenderName.ShouldBe(PurgeSeed.SenderMarker);

        var later = await RunAsync(Written.AddDays(93));

        later.ShouldBe(new NotePurgeResult(0, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_pending_chat_reference_captured_recently_whose_message_is_older_than_the_floor_is_removed_in_one_run()
    {
        var now = Written.AddDays(100);
        await PurgeSeed.AddWaitingRefAsync(
            SlackAccount, PurgeSeed.ChatId, ProcessingState.Pending, now.AddDays(-1), ChatContext.DirectMessage, MessagePlatform.Slack,
            receivedUtc: now.AddDays(-PipelineDefaults.NoteRetentionDays));

        var result = await RunAsync(now);

        result.ShouldBe(new NotePurgeResult(0, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_note_with_a_future_deadline_an_expected_action_and_top_importance_goes_like_any_other()
    {
        await PurgeSeed.AddNoteAsync(
            MailAccount, MailId(10), Written, deadline: DateOnly.FromDateTime(Written.AddDays(200)), expectedAction: "Reply by Friday");

        await RunAsync(Written.AddDays(91));

        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_done_note_and_a_kept_open_note_go_like_any_other()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), Written, doneUtc: Written.AddDays(80));
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(11), Written, expectedAction: "Call back", keptOpenUtc: Written.AddDays(89));

        var result = await RunAsync(Written.AddDays(91));

        result.ShouldBe(new NotePurgeResult(2, 2, 0));
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_reference_without_a_note_follows_its_own_age_and_the_same_rule()
    {
        var now = Written.AddDays(100);
        await PurgeSeed.AddWaitingRefAsync(MailAccount, MailId(11), ProcessingState.Pending, now.AddDays(-91));
        await PurgeSeed.AddWaitingRefAsync(MailAccount, MailId(12), ProcessingState.Failed, now.AddDays(-91));
        await PurgeSeed.AddWaitingRefAsync(MailAccount, MailId(13), ProcessingState.Bulk, now.AddDays(-89));
        await PurgeSeed.AddWaitingRefAsync(
            SlackAccount, PurgeSeed.ChatId, ProcessingState.Pending, now.AddDays(-91), ChatContext.DirectMessage, MessagePlatform.Slack);

        var result = await RunAsync(now);

        result.ShouldBe(new NotePurgeResult(0, 3, 0));
        (await PurgeSeed.RefsAsync()).Select(message => (message.ExternalId, message.State)).ShouldBe(
            [(MailId(13), ProcessingState.Bulk)]);
    }

    [Test]
    public async Task A_reference_captured_95_days_ago_keeps_itself_while_its_note_is_young()
    {
        var now = Written.AddDays(100);
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), now.AddDays(-5), referenceCreatedUtc: now.AddDays(-95));

        var result = await RunAsync(now);

        result.IsEmpty.ShouldBeTrue();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(1);
        (await PurgeSeed.RefsAsync()).Single().SenderName.ShouldBe(PurgeSeed.SenderMarker);
    }

    [Test]
    public async Task Nothing_of_another_account_is_touched_and_cursor_rows_stay()
    {
        await PurgeSeed.AddMailAccountAsync(OtherAccount, Validity, Position);
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), Written);
        await PurgeSeed.AddNoteAsync(OtherAccount, MailId(10), Written.AddDays(50));
        await PurgeSeed.AddCursorAsync(SlackAccount, "1795766000.000009");
        var otherBefore = await PurgeSeed.SnapshotAsync(OtherAccount);
        var cursorsBefore = await PurgeSeed.CursorsAsync();

        await RunAsync(Written.AddDays(91));

        (await PurgeSeed.SnapshotAsync(OtherAccount)).ShouldBe(otherBefore);
        (await PurgeSeed.CursorsAsync()).ShouldBe(cursorsBefore);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_second_run_changes_nothing()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), Written);
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(2000), Written);
        await PurgeSeed.AddNoteAsync(SlackAccount, PurgeSeed.ChatId, Written, ChatContext.DirectMessage, MessagePlatform.Slack);
        await RunAsync(Written.AddDays(91));
        var mailAfter = await PurgeSeed.SnapshotAsync(MailAccount);
        var slackAfter = await PurgeSeed.SnapshotAsync(SlackAccount);

        var again = await RunAsync(Written.AddDays(92));

        again.IsEmpty.ShouldBeTrue();
        (await PurgeSeed.SnapshotAsync(MailAccount)).ShouldBe(mailAfter);
        (await PurgeSeed.SnapshotAsync(SlackAccount)).ShouldBe(slackAfter);
    }

    [Test]
    public async Task A_run_works_through_more_rows_than_one_batch_and_stops_at_the_cap_of_batches()
    {
        foreach (var uid in Enumerable.Range(1, 5))
        {
            await PurgeSeed.AddNoteAsync(MailAccount, MailId(uid), Written);
        }

        var capped = await RunAsync(Written.AddDays(91), batchSize: 2, maxBatches: 2);

        capped.NotesDeleted.ShouldBe(4);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(1);

        var rest = await RunAsync(Written.AddDays(91), batchSize: 2, maxBatches: 2);

        rest.NotesDeleted.ShouldBe(1);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_batch_with_room_left_takes_waiting_references_after_the_expired_notes()
    {
        var now = Written.AddDays(100);
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(1), Written);
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(2), Written);
        foreach (var uid in Enumerable.Range(3, 3))
        {
            await PurgeSeed.AddWaitingRefAsync(MailAccount, MailId(uid), ProcessingState.Failed, now.AddDays(-95));
        }

        var result = await RunAsync(now, batchSize: 3, maxBatches: 10);

        result.ShouldBe(new NotePurgeResult(2, 5, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task More_bare_mail_references_beyond_the_position_than_one_batch_do_not_block_a_removable_one_behind_them()
    {
        var now = Written.AddDays(200);
        foreach (var uid in Enumerable.Range(1, 3))
        {
            await PurgeSeed.AddWaitingRefAsync(MailAccount, MailId(Position + uid), ProcessingState.Expired, Written.AddDays(uid));
        }

        await PurgeSeed.AddWaitingRefAsync(MailAccount, MailId(5), ProcessingState.Expired, Written.AddDays(10));

        var result = await RunAsync(now, batchSize: 2, maxBatches: 10);

        result.ShouldBe(new NotePurgeResult(0, 1, 0));
        (await PurgeSeed.RefsAsync()).Select(message => message.ExternalId)
            .ShouldBe([MailId(Position + 1), MailId(Position + 2), MailId(Position + 3)], ignoreOrder: true);
    }

    [Test]
    public async Task The_log_line_names_counts_only_and_a_run_that_finds_nothing_logs_nothing()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, MailId(10), Written);
        var logs = new LogCapture();

        await RunAsync(Written.AddDays(91), logger: new CapturingLogger<NotePurgeService>(logs));
        await RunAsync(Written.AddDays(92), logger: new CapturingLogger<NotePurgeService>(logs));

        var line = logs.Messages.Single();
        line.ShouldContain("1 notes deleted");
        line.ShouldContain("1 references removed");
        line.ShouldContain("0 references bared");
        line.ShouldNotContain(PurgeSeed.SenderMarker);
        line.ShouldNotContain(PurgeSeed.SubjectMarker);
        line.ShouldNotContain(MailId(10));
    }

    private static string MailId(long uid) => ExternalMessageId.Build(Validity, uid);

    private static async Task<NotePurgeResult> RunAsync(
        DateTime nowUtc, DistillOptions? options = null, int batchSize = NotePurgeDefaults.BatchSize,
        int maxBatches = NotePurgeDefaults.MaxBatchesPerPass, ILogger<NotePurgeService>? logger = null)
    {
        await using var context = TestDatabase.CreateContext();
        var service = new NotePurgeService(
            new MessagePurgeRepository(context), new FixedClock(nowUtc), Options.Create(options ?? new DistillOptions { NotePurgeEnabled = true }),
            logger ?? NullLogger<NotePurgeService>.Instance, batchSize, maxBatches, TimeSpan.Zero);
        return await service.PurgeAsync(CancellationToken.None);
    }
}
