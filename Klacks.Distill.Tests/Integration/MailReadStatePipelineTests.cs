// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The read state a mailbox reports reaches the notes through real passes: read, unread again, gone, an old UID validity, the
/// switch, a failed flags read, and the owner's rule that reading is not doing (decision of 2026-12-07: a note with an expected
/// action or a deadline stays open, read or gone), revised for deletion only (decision of 2026-12-08: a mail found in the trash
/// steps its note back as deleted, also with an expected action or a deadline).
/// </summary>
[TestFixture]
public class MailReadStatePipelineTests
{
    private static readonly Guid Account = MailReadStatePipelineRig.AccountId;
    private static readonly DateTime Later = MailReadStatePipelineRig.Start.AddHours(1);
    private static readonly DateOnly Deadline = new(2026, 12, 20);

    private MailReadStatePipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MailReadStatePipelineRig();
    }

    [Test]
    public async Task The_next_pass_steps_a_note_back_once_its_mail_is_read()
    {
        await FirstPassAsync(SourceReadState.Unread, 10);

        _rig.Reader.ReadStates[10] = SourceReadState.Read;
        await SecondPassAsync();

        _rig.Reader.ReceivedReadStateRequests[1]!.CheckUids.ShouldBe([10L]);
        var note = await NoteAsync(10);
        note.SourceReadState.ShouldBe(SourceReadState.Read);
        note.SourceReadUtc.ShouldBe(Later);
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.ReadInSource));
    }

    [Test]
    public async Task A_mail_marked_unread_again_brings_its_note_back()
    {
        await FirstPassAsync(SourceReadState.Read, 10);

        _rig.Reader.ReadStates[10] = SourceReadState.Unread;
        await SecondPassAsync();

        var note = await NoteAsync(10);
        note.SourceReadState.ShouldBe(SourceReadState.Unread);
        note.SourceReadUtc.ShouldBeNull();
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.Open, null));
    }

    [Test]
    public async Task A_mail_gone_from_the_folder_steps_back_as_gone_not_as_read()
    {
        await FirstPassAsync(SourceReadState.Unread, 10);

        _rig.Reader.ReadStates.Remove(10);
        await SecondPassAsync();

        (await NoteAsync(10)).SourceReadState.ShouldBe(SourceReadState.Gone);
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.GoneFromInbox));
    }

    [TestCase(SourceReadState.Read)]
    [TestCase(SourceReadState.Gone)]
    public async Task A_mail_with_an_expected_action_stays_open_when_it_is_read_or_gone(SourceReadState reported)
    {
        _rig.Distiller.NoteFactory = _ => new DistilledNote("Topic", "Gist", "Reply to Anna", null, 3, "Reason", "en", NoteKind.Request);
        await FirstPassAsync(SourceReadState.Unread, 10);

        Report(10, reported);
        await SecondPassAsync();

        (await NoteAsync(10)).SourceReadState.ShouldBe(reported);
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.Open, NoteStateReason.HeldByAction));
    }

    [TestCase(SourceReadState.Read)]
    [TestCase(SourceReadState.Gone)]
    public async Task A_mail_with_a_deadline_stays_open_when_it_is_read_or_gone(SourceReadState reported)
    {
        _rig.Distiller.NoteFactory = _ => new DistilledNote("Topic", "Gist", null, Deadline, 3, "Reason", "en", NoteKind.Request);
        await FirstPassAsync(SourceReadState.Unread, 10);

        Report(10, reported);
        await SecondPassAsync();

        (await NoteAsync(10)).SourceReadState.ShouldBe(reported);
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.Open, NoteStateReason.HeldByDeadline));
    }

    [Test]
    public async Task A_mail_deleted_into_the_trash_steps_back_as_deleted_even_with_an_expected_action_and_stays_deleted()
    {
        _rig.Distiller.NoteFactory = _ => new DistilledNote("Topic", "Gist", "Reply to Anna", Deadline, 3, "Reason", "en", NoteKind.Request);
        await FirstPassAsync(SourceReadState.Read, 10);

        _rig.Reader.ReadStates.Remove(10);
        _rig.Reader.TrashedMessageIds.Add(MailReadStatePipelineRig.MessageIdOf(10));
        await SecondPassAsync();

        _rig.Reader.ReceivedReadStateRequests[1]!.TrashCheckMessageIds
            .ShouldBe(new Dictionary<long, string> { [10] = MailReadStatePipelineRig.MessageIdOf(10) });
        var note = await NoteAsync(10);
        note.SourceReadState.ShouldBe(SourceReadState.Deleted);
        note.SourceReadUtc.ShouldBe(Later);
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.DeletedInSource));

        _rig.Reader.TrashedMessageIds.Clear();
        await _rig.RunAsync();

        _rig.Reader.ReceivedReadStateRequests[2]!.CheckUids.ShouldBeEmpty();
        (await NoteAsync(10)).SourceReadState.ShouldBe(SourceReadState.Deleted);
    }

    [Test]
    public async Task A_note_already_gone_is_not_looked_up_in_the_trash_again()
    {
        await FirstPassAsync(SourceReadState.Unread, 10);
        _rig.Reader.ReadStates.Remove(10);
        await SecondPassAsync();

        _rig.Reader.TrashedMessageIds.Add(MailReadStatePipelineRig.MessageIdOf(10));
        await _rig.RunAsync();

        _rig.Reader.ReceivedReadStateRequests[2]!.CheckUids.ShouldBe([10L]);
        _rig.Reader.ReceivedReadStateRequests[2]!.TrashCheckMessageIds.ShouldBeEmpty();
        (await NoteAsync(10)).SourceReadState.ShouldBe(SourceReadState.Gone);
    }

    [Test]
    public async Task A_mail_with_an_expected_action_already_read_at_capture_stays_open()
    {
        _rig.Distiller.NoteFactory = _ => new DistilledNote("Topic", "Gist", "Reply to Anna", null, 3, "Reason", "en", NoteKind.Request);

        await FirstPassAsync(SourceReadState.Read, 10);

        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.Open, NoteStateReason.HeldByAction));
    }

    [Test]
    public async Task With_both_switches_off_no_read_state_is_asked_and_the_note_stays_unknown()
    {
        _rig.Reader.AnsweredUids.Add(10);
        await FirstPassAsync(SourceReadState.Read, 10, stepBackWhenRead: false, stepBackWhenAnswered: false);

        _rig.Reader.ReceivedReadStateRequests.ShouldBe([null]);
        var note = await NoteAsync(10);
        note.SourceReadState.ShouldBe(SourceReadState.Unknown);
        note.SourceAnswered.ShouldBeFalse();
    }

    [Test]
    public async Task With_only_the_answered_switch_on_the_mailbox_is_still_asked_and_an_answered_mail_steps_back()
    {
        await FirstPassAsync(SourceReadState.Unread, 10, stepBackWhenRead: false, stepBackWhenAnswered: true);

        _rig.Reader.ReadStates[10] = SourceReadState.Read;
        _rig.Reader.AnsweredUids.Add(10);
        await SecondPassAsync();

        _rig.Reader.ReceivedReadStateRequests[1]!.CheckUids.ShouldBe([10L]);
        (await NoteAsync(10)).SourceAnswered.ShouldBeTrue();
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.AnsweredInSource));
    }

    [Test]
    public async Task An_answered_mail_steps_back_as_answered_even_with_an_expected_action_and_a_later_move_keeps_it_answered()
    {
        _rig.Distiller.NoteFactory = _ => new DistilledNote("Topic", "Gist", "Reply to Anna", Deadline, 3, "Reason", "en", NoteKind.Request);
        await FirstPassAsync(SourceReadState.Unread, 10);

        _rig.Reader.ReadStates[10] = SourceReadState.Read;
        _rig.Reader.AnsweredUids.Add(10);
        await SecondPassAsync();
        var answered = await NoteAsync(10);

        _rig.Reader.ReadStates.Remove(10);
        _rig.Clock.UtcNow = Later.AddHours(1);
        await _rig.RunAsync();
        var moved = await NoteAsync(10);

        answered.SourceAnswered.ShouldBeTrue();
        answered.SourceCheckedUtc.ShouldBe(Later);
        moved.SourceReadState.ShouldBe(SourceReadState.Gone);
        moved.SourceAnswered.ShouldBeTrue();
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.AnsweredInSource));
    }

    [Test]
    public async Task A_mail_already_answered_when_it_is_first_read_starts_answered()
    {
        _rig.Reader.AnsweredUids.Add(10);

        await FirstPassAsync(SourceReadState.Read, 10);

        (await NoteAsync(10)).SourceAnswered.ShouldBeTrue();
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.AnsweredInSource));
    }

    [Test]
    public async Task With_the_answered_switch_off_an_answered_mail_with_a_task_stays_open_and_says_so()
    {
        _rig.Distiller.NoteFactory = _ => new DistilledNote("Topic", "Gist", "Reply to Anna", null, 3, "Reason", "en", NoteKind.Request);
        await FirstPassAsync(SourceReadState.Unread, 10, stepBackWhenRead: true, stepBackWhenAnswered: false);

        _rig.Reader.ReadStates[10] = SourceReadState.Read;
        _rig.Reader.AnsweredUids.Add(10);
        await SecondPassAsync();

        (await NoteAsync(10)).SourceAnswered.ShouldBeTrue();
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.Open, NoteStateReason.AnsweredTaskOpen));
    }

    [Test]
    public async Task A_mail_no_longer_answered_brings_its_note_back()
    {
        _rig.Reader.AnsweredUids.Add(10);
        await FirstPassAsync(SourceReadState.Unread, 10, stepBackWhenRead: false, stepBackWhenAnswered: true);

        _rig.Reader.AnsweredUids.Clear();
        await SecondPassAsync();

        (await NoteAsync(10)).SourceAnswered.ShouldBeFalse();
        (await VerdictAsync(10)).ShouldBe(new NoteStateVerdict(NoteState.Open, null));
    }

    [Test]
    public async Task A_failed_flags_read_writes_nothing_and_the_new_mail_is_still_distilled()
    {
        await FirstPassAsync(SourceReadState.Unread, 10);

        _rig.Reader.ReadStates[10] = SourceReadState.Read;
        _rig.Reader.ReadStateFails = true;
        _rig.Reader.MessagesByAccount[Account] = [MailReadStatePipelineRig.Mail(10), MailReadStatePipelineRig.Mail(11)];
        var second = await SecondPassAsync();

        second.Distilled.ShouldBe(1);
        var checkedNote = await NoteAsync(10);
        checkedNote.SourceReadState.ShouldBe(SourceReadState.Unread);
        checkedNote.SourceCheckedUtc.ShouldBe(MailReadStatePipelineRig.Start);
        (await NoteAsync(11)).SourceReadState.ShouldBe(SourceReadState.Unknown);
    }

    [Test]
    public async Task A_new_uid_validity_sets_the_older_notes_to_unknown_also_with_the_switch_off()
    {
        await FirstPassAsync(SourceReadState.Read, 10);
        await SetSwitchAsync(false);

        _rig.Reader.CurrentUidValidity = FakeSourceReader.UidValidity + 1;
        _rig.Reader.MessagesByAccount[Account] = [];
        await SecondPassAsync();

        var note = await NoteAsync(10);
        note.SourceReadState.ShouldBe(SourceReadState.Unknown);
        note.SourceReadUtc.ShouldBeNull();
    }

    [Test]
    public async Task An_unchanged_state_is_not_written_again()
    {
        await FirstPassAsync(SourceReadState.Read, 10);

        await SecondPassAsync();

        var note = await NoteAsync(10);
        note.SourceReadUtc.ShouldBe(MailReadStatePipelineRig.Start);
        note.SourceCheckedUtc.ShouldBe(MailReadStatePipelineRig.Start);
    }

    [Test]
    public async Task A_note_marked_done_is_not_asked_for_again()
    {
        await FirstPassAsync(SourceReadState.Unread, 10, 11);
        await using (var context = TestDatabase.CreateContext())
        {
            var referenceId = await context.MessageRefs.Where(reference => reference.ExternalId == MailReadStatePipelineRig.IdOf(10))
                .Select(reference => reference.Id).SingleAsync();
            await context.MessageNotes.Where(note => note.MessageRefId == referenceId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(note => note.DoneUtc, MailReadStatePipelineRig.Start));
        }

        await SecondPassAsync();

        _rig.Reader.ReceivedReadStateRequests[1]!.CheckUids.ShouldBe([11L]);
    }

    private async Task FirstPassAsync(
        SourceReadState atCapture, long uid, long? secondUid = null, bool stepBackWhenRead = true, bool stepBackWhenAnswered = true)
    {
        await _rig.AddAccountAsync(stepBackWhenRead, stepBackWhenAnswered);
        var uids = secondUid is { } second ? new[] { uid, second } : [uid];
        foreach (var each in uids)
        {
            _rig.Reader.ReadStates[each] = atCapture;
        }

        _rig.Reader.MessagesByAccount[Account] = uids.Select(each => MailReadStatePipelineRig.Mail(each)).ToList();
        (await _rig.RunAsync()).Distilled.ShouldBe(uids.Length);
    }

    private Task FirstPassAsync(SourceReadState atCapture, long uid, bool stepBackWhenRead, bool stepBackWhenAnswered = true) =>
        FirstPassAsync(atCapture, uid, null, stepBackWhenRead, stepBackWhenAnswered);

    private async Task<PipelineRunResult> SecondPassAsync()
    {
        _rig.Clock.UtcNow = Later;
        return await _rig.RunAsync();
    }

    private void Report(long uid, SourceReadState reported)
    {
        if (reported == SourceReadState.Gone)
        {
            _rig.Reader.ReadStates.Remove(uid);
        }
        else
        {
            _rig.Reader.ReadStates[uid] = reported;
        }
    }

    private static async Task SetSwitchAsync(bool enabled)
    {
        await using var context = TestDatabase.CreateContext();
        await context.SourceAccounts.Where(account => account.Id == Account)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.StepBackWhenRead, enabled));
    }

    private static Task<MessageNote> NoteAsync(long uid) => MailReadStateSeed.ReadAsync(Account, MailReadStatePipelineRig.IdOf(uid));

    private static async Task<NoteStateVerdict> VerdictAsync(long uid)
    {
        var note = await NoteAsync(uid);
        await using var context = TestDatabase.CreateContext();
        var switches = await context.SourceAccounts.Where(account => account.Id == Account)
            .Select(account => new { account.StepBackWhenRead, account.StepBackWhenAnswered }).SingleAsync();
        return NoteStateRule.Evaluate(new NoteStateFacts(
            note.DoneUtc, note.KeptOpenUtc, note.SourceReadState, switches.StepBackWhenRead, note.ExpectedAction, note.Deadline,
            note.SourceAnswered, switches.StepBackWhenAnswered));
    }
}
