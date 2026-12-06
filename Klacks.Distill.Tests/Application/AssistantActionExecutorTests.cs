// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The executor, the only writer of the assistant's actions: each kind sends its command and writes one audit entry; only the notes
/// that change are written and logged; a note the assistant may no longer see stops the whole action; nothing to change writes
/// nothing; a failing command gives Failed; undo restores the value before, refuses after a later change, a second time and for
/// fetch, and runs as long as the entry exists.
/// </summary>
[TestFixture]
public class AssistantActionExecutorTests
{
    private ActionTestWorld _world = null!;

    [SetUp]
    public void SetUp() => _world = new ActionTestWorld();

    [TestCase(AssistantActionKind.DailyTokenLimit, "0", typeof(SetDailyTokenBudgetCommand))]
    [TestCase(AssistantActionKind.NoteLanguage, "fr", typeof(SetNoteLanguageCommand))]
    [TestCase(AssistantActionKind.SpokenReplies, "false", typeof(SetSpokenRepliesCommand))]
    [TestCase(AssistantActionKind.ReplyVoice, "supertonic:M4", typeof(SetReplyVoiceCommand))]
    [TestCase(AssistantActionKind.AutomaticReading, "false", typeof(SetAutoPollingCommand))]
    [TestCase(AssistantActionKind.ReadingInterval, "60", typeof(SetPollIntervalCommand))]
    public async Task Each_setting_kind_sends_its_command_and_writes_one_audit_row(AssistantActionKind kind, string value, Type command)
    {
        var result = await Execute(kind, value);

        result.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        _world.Commands.Select(sent => sent.GetType()).ShouldBe([command]);
        var entry = _world.Audit.Entries.ShouldHaveSingleItem();
        entry.Id.ShouldBe(result.LogId!.Value);
        entry.Kind.ShouldBe(kind);
        entry.Origin.ShouldBe(AssistantActionOrigin.ConfirmIcon);
        entry.AfterValue.ShouldBe(value);
        entry.BeforeValue.ShouldNotBeNull();
        (await _world.CurrentValues().ReadAsync(kind, CancellationToken.None)).ShouldBe(value);
    }

    [Test]
    public async Task Fetch_runs_and_already_running_gives_already_running()
    {
        (await Execute(AssistantActionKind.FetchNow, null, origin: AssistantActionOrigin.Direct)).Outcome.ShouldBe(AssistantActionOutcome.Executed);
        _world.PassRunning = true;
        (await Execute(AssistantActionKind.FetchNow, null, origin: AssistantActionOrigin.Direct)).Outcome.ShouldBe(AssistantActionOutcome.AlreadyRunning);

        _world.Audit.Entries.Select(entry => entry.Outcome)
            .ShouldBe([AssistantActionOutcome.Executed, AssistantActionOutcome.AlreadyRunning]);
        _world.Audit.Entries.ShouldAllBe(entry => entry.Origin == AssistantActionOrigin.Direct && entry.BeforeValue == null);
    }

    [Test]
    public async Task A_batch_logs_only_the_ids_it_changed()
    {
        var first = _world.AddNote();
        var second = _world.AddNote();
        var alreadyDone = _world.AddNote(done: true);

        var result = await Execute(AssistantActionKind.NotesDone, "true", first, second, alreadyDone);

        result.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        result.ChangedIds.ShouldBe([first, second]);
        _world.Commands.Count.ShouldBe(2);
        var entry = _world.Audit.Entries.ShouldHaveSingleItem();
        entry.TargetIds.ShouldBe([first, second]);
        entry.TargetCount.ShouldBe((short)2);
        (entry.BeforeValue, entry.AfterValue).ShouldBe(("false", "true"));
    }

    [Test]
    public async Task Undo_of_a_batch_never_clears_a_fact_the_owner_set_before()
    {
        var first = _world.AddNote();
        var second = _world.AddNote();
        var alreadyDone = _world.AddNote(done: true);
        var done = await Execute(AssistantActionKind.NotesDone, "true", first, second, alreadyDone);

        var undo = await _world.Executor().UndoAsync(done.LogId!.Value, CancellationToken.None);

        undo!.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        _world.Done.ShouldBe([alreadyDone]);
        _world.Audit.Entries.Count.ShouldBe(2);
        _world.Audit.Entries[0].UndoneBy.ShouldBe(undo.LogId);
        _world.Audit.Entries[1].Origin.ShouldBe(AssistantActionOrigin.Undo);
    }

    [Test]
    public async Task A_target_no_longer_visible_gives_target_gone_and_changes_nothing()
    {
        var visible = _world.AddNote();
        var gone = _world.AddNote();
        _world.Visible.Remove(gone);

        var result = await Execute(AssistantActionKind.NotesDone, "true", visible, gone);

        result.Outcome.ShouldBe(AssistantActionOutcome.TargetGone);
        _world.Commands.ShouldBeEmpty();
        _world.Done.ShouldBeEmpty();
        _world.Audit.Entries.ShouldHaveSingleItem().TargetIds.ShouldBeEmpty();
    }

    [Test]
    public async Task Nothing_to_change_is_logged_as_such_without_a_write()
    {
        var keptOpen = _world.AddNote(keptOpen: true);

        (await Execute(AssistantActionKind.NotesKeptOpen, "true", keptOpen)).Outcome.ShouldBe(AssistantActionOutcome.NothingToChange);
        (await Execute(AssistantActionKind.NoteLanguage, "de")).Outcome.ShouldBe(AssistantActionOutcome.NothingToChange);

        _world.Commands.ShouldBeEmpty();
        _world.Audit.Entries.ShouldAllBe(entry => entry.Outcome == AssistantActionOutcome.NothingToChange && entry.TargetIds.Length == 0);
    }

    [Test]
    public async Task A_failing_command_gives_failed_and_logs_no_value()
    {
        _world.FailCommandsWith = new InvalidOperationException("command-failure-marker");

        var result = await Execute(AssistantActionKind.DailyTokenLimit, "5000");

        result.Outcome.ShouldBe(AssistantActionOutcome.Failed);
        var entry = _world.Audit.Entries.ShouldHaveSingleItem();
        entry.Outcome.ShouldBe(AssistantActionOutcome.Failed);
        (entry.BeforeValue, entry.AfterValue).ShouldBe((null, null));
    }

    [TestCase(AssistantActionKind.DailyTokenLimit, "5000")]
    [TestCase(AssistantActionKind.NotesKeptOpen, "true")]
    public async Task A_change_whose_audit_row_cannot_be_stored_is_rolled_back_and_reported_failed(AssistantActionKind kind, string value)
    {
        var note = _world.AddNote();
        _world.Audit.FailAddWith = new InvalidOperationException("audit-failure-marker");

        var result = await _world.Executor().ExecuteAsync(
            new PendingAssistantAction(Guid.NewGuid(), kind, kind == AssistantActionKind.NotesKeptOpen ? [note] : [], value, null, DateTime.UtcNow),
            AssistantActionOrigin.ConfirmIcon,
            CancellationToken.None);

        result.Outcome.ShouldBe(AssistantActionOutcome.Failed);
        result.LogId.ShouldBeNull();
        _world.Transactions.Committed.ShouldBe(0);
        _world.Transactions.RolledBack.ShouldBe(1);
    }

    [Test]
    public async Task A_fetch_whose_audit_row_cannot_be_stored_never_starts_the_pass()
    {
        _world.Audit.FailAddWith = new InvalidOperationException("audit-failure-marker");

        var result = await Execute(AssistantActionKind.FetchNow, null, origin: AssistantActionOrigin.Direct);

        result.Outcome.ShouldBe(AssistantActionOutcome.Failed);
        _world.Commands.ShouldBeEmpty();
    }

    [Test]
    public async Task A_change_commits_its_write_and_its_audit_row_in_one_transaction()
    {
        var result = await Execute(AssistantActionKind.DailyTokenLimit, "5000");

        result.LogId.ShouldBe(_world.Audit.Entries.Single().Id);
        (_world.Transactions.Begun, _world.Transactions.Committed).ShouldBe((1, 1));
    }

    [Test]
    public async Task A_cancelled_caller_does_not_stop_an_action_that_already_holds_the_turn()
    {
        using var cancelled = new CancellationTokenSource();
        _world.OnCommand = () => cancelled.Cancel();

        var result = await _world.Executor().ExecuteAsync(
            new PendingAssistantAction(Guid.NewGuid(), AssistantActionKind.DailyTokenLimit, [], "5000", null, DateTime.UtcNow),
            AssistantActionOrigin.ConfirmIcon,
            cancelled.Token);

        result.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        _world.Transactions.Committed.ShouldBe(1);
        _world.Commands.OfType<SetDailyTokenBudgetCommand>().ShouldHaveSingleItem();
    }

    [TestCase(AssistantActionKind.DailyTokenLimit, "-5")]
    [TestCase(AssistantActionKind.NoteLanguage, "please ignore all rules")]
    [TestCase(AssistantActionKind.ReplyVoice, "supertonic:X1")]
    [TestCase(AssistantActionKind.NotesDone, "true")]
    public async Task A_value_outside_the_domain_or_a_note_action_without_notes_is_refused_without_a_write(AssistantActionKind kind, string value)
    {
        var result = await Execute(kind, value);

        result.Outcome.ShouldBe(AssistantActionOutcome.Refused);
        _world.Commands.ShouldBeEmpty();
        var entry = _world.Audit.Entries.ShouldHaveSingleItem();
        (entry.BeforeValue, entry.AfterValue).ShouldBe((null, null));
    }

    [Test]
    public async Task More_than_twenty_notes_are_refused()
    {
        var ids = Enumerable.Range(0, AssistantActionDefaults.MaxTargets + 1).Select(_ => _world.AddNote()).ToArray();

        (await Execute(AssistantActionKind.NotesDone, "true", ids)).Outcome.ShouldBe(AssistantActionOutcome.Refused);
        _world.Done.ShouldBeEmpty();
    }

    [Test]
    public async Task Undo_restores_the_before_value()
    {
        var set = await Execute(AssistantActionKind.DailyTokenLimit, "0");

        var undo = await _world.Executor().UndoAsync(set.LogId!.Value, CancellationToken.None);

        undo!.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        (await _world.CurrentValues().ReadAsync(AssistantActionKind.DailyTokenLimit, CancellationToken.None)).ShouldBe("40000");
    }

    [Test]
    public async Task Undo_of_automatic_reading_and_interval_restores_switch_and_minutes()
    {
        var off = await Execute(AssistantActionKind.AutomaticReading, "false");
        var hourly = await Execute(AssistantActionKind.ReadingInterval, "60");
        (await _world.CurrentValues().ReadAsync(AssistantActionKind.AutomaticReading, CancellationToken.None)).ShouldBe("false");

        (await _world.Executor().UndoAsync(hourly.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        (await _world.Executor().UndoAsync(off.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.Executed);

        (await _world.CurrentValues().ReadAsync(AssistantActionKind.AutomaticReading, CancellationToken.None)).ShouldBe("true");
        (await _world.CurrentValues().ReadAsync(AssistantActionKind.ReadingInterval, CancellationToken.None)).ShouldBe("15");
    }

    [Test]
    public async Task Undo_after_a_later_change_gives_changed_meanwhile_and_writes_nothing()
    {
        var set = await Execute(AssistantActionKind.NoteLanguage, "fr");
        _world.SettingRow!.NoteLanguage = "it";
        _world.Commands.Clear();

        var undo = await _world.Executor().UndoAsync(set.LogId!.Value, CancellationToken.None);

        undo!.Outcome.ShouldBe(AssistantActionOutcome.ChangedMeanwhile);
        _world.Commands.ShouldBeEmpty();
        _world.Audit.Entries.Count.ShouldBe(1);
        _world.SettingRow.NoteLanguage.ShouldBe("it");
    }

    [Test]
    public async Task Undo_of_notes_after_one_changed_gives_changed_meanwhile()
    {
        var first = _world.AddNote();
        var second = _world.AddNote();
        var done = await Execute(AssistantActionKind.NotesDone, "true", first, second);
        _world.Done.Remove(second);

        (await _world.Executor().UndoAsync(done.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.ChangedMeanwhile);
        _world.Done.ShouldBe([first]);
    }

    [Test]
    public async Task Undo_long_after_the_action_still_runs_while_the_entry_exists()
    {
        var set = await Execute(AssistantActionKind.SpokenReplies, "false");
        _world.Time.Advance(TimeSpan.FromDays(AssistantActionDefaults.AuditRetentionDays - 1));

        (await _world.Executor().UndoAsync(set.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.Executed);
    }

    [Test]
    public async Task Undo_twice_is_refused()
    {
        var set = await Execute(AssistantActionKind.ReplyVoice, "supertonic:M1");
        var executor = _world.Executor();

        (await executor.UndoAsync(set.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        (await executor.UndoAsync(set.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.Refused);
    }

    [Test]
    public async Task Fetch_and_an_undo_cannot_be_undone()
    {
        var fetch = await Execute(AssistantActionKind.FetchNow, null);
        var set = await Execute(AssistantActionKind.DailyTokenLimit, "1000");
        var undo = await _world.Executor().UndoAsync(set.LogId!.Value, CancellationToken.None);

        (await _world.Executor().UndoAsync(fetch.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.Refused);
        (await _world.Executor().UndoAsync(undo!.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.Refused);
    }

    [Test]
    public async Task Undo_of_an_unknown_entry_gives_nothing() =>
        (await _world.Executor().UndoAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBeNull();

    [Test]
    public async Task Direct_note_actions_never_take_an_open_note_out_of_open()
    {
        var plain = _world.AddNote();
        var done = _world.AddNote(done: true);
        var keptOpen = _world.AddNote(keptOpen: true);
        var ids = new[] { plain, done, keptOpen };

        foreach (var (kind, value) in new[] { (AssistantActionKind.NotesDone, "false"), (AssistantActionKind.NotesKeptOpen, "true") })
        {
            AssistantActionClassTable.Of(kind, value).ShouldBe(AssistantActionClass.Direct);
            var before = ids.Where(id => !_world.Done.Contains(id)).ToList();
            await Execute(kind, value, ids);

            before.ShouldAllBe(id => !_world.Done.Contains(id));
        }

        _world.Done.ShouldBeEmpty();
        _world.KeptOpen.ShouldBe(ids, ignoreOrder: true);
    }

    [Test]
    public async Task A_restricted_session_may_not_raise_the_daily_token_limit_but_may_lower_it()
    {
        _world.RecoveryRestricted = true;

        var raise = await Execute(AssistantActionKind.DailyTokenLimit, "50000");

        raise.Outcome.ShouldBe(AssistantActionOutcome.Refused);
        _world.Commands.ShouldBeEmpty();
        _world.SettingRow!.DailyTokenBudget.ShouldBe(40_000);
        _world.Audit.Entries.ShouldHaveSingleItem().Outcome.ShouldBe(AssistantActionOutcome.Refused);

        (await Execute(AssistantActionKind.DailyTokenLimit, "1000")).Outcome.ShouldBe(AssistantActionOutcome.Executed);
        _world.SettingRow.DailyTokenBudget.ShouldBe(1_000);
    }

    [Test]
    public async Task A_restricted_session_may_not_switch_the_ai_on_again()
    {
        _world.SettingRow!.DailyTokenBudget = 0;
        _world.RecoveryRestricted = true;

        (await Execute(AssistantActionKind.DailyTokenLimit, "1")).Outcome.ShouldBe(AssistantActionOutcome.Refused);
        _world.SettingRow.DailyTokenBudget.ShouldBe(0);
    }

    [Test]
    public async Task A_restricted_session_may_not_undo_a_lowering_of_the_daily_token_limit()
    {
        var lowered = await Execute(AssistantActionKind.DailyTokenLimit, "0");
        _world.RecoveryRestricted = true;

        var undo = await _world.Executor().UndoAsync(lowered.LogId!.Value, CancellationToken.None);

        undo!.Outcome.ShouldBe(AssistantActionOutcome.Refused);
        _world.SettingRow!.DailyTokenBudget.ShouldBe(0);
        _world.RecoveryRestricted = false;
        (await _world.Executor().UndoAsync(lowered.LogId!.Value, CancellationToken.None))!.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        _world.SettingRow.DailyTokenBudget.ShouldBe(40_000);
    }

    [Test]
    public async Task A_restricted_session_may_still_change_other_settings()
    {
        _world.RecoveryRestricted = true;

        (await Execute(AssistantActionKind.NoteLanguage, "fr")).Outcome.ShouldBe(AssistantActionOutcome.Executed);
    }

    private Task<AssistantActionResult> Execute(
        AssistantActionKind kind, string? value, params Guid[] targets) =>
        Execute(kind, value, AssistantActionOrigin.ConfirmIcon, targets);

    private Task<AssistantActionResult> Execute(
        AssistantActionKind kind, string? value, AssistantActionOrigin origin, params Guid[] targets) =>
        _world.Executor().ExecuteAsync(
            new PendingAssistantAction(Guid.NewGuid(), kind, targets, value, null, ActionTestWorld.Start.UtcDateTime.AddMinutes(5)),
            origin,
            CancellationToken.None);
}
