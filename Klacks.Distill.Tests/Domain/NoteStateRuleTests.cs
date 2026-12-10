// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;
using static Klacks.Distill.Tests.Domain.NoteStateCombinations;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The truth table of the note state (plan 1j-A, "The state table"). Rows T4–T9 are written out with their expected result; T1–T3
/// have one fixed expected result each over all their combinations. T9 (owner decision of 2026-12-08): a mail deleted in its source
/// steps back as deleted, also with an expected action or a deadline. T10 and T11 (owner decision of 2026-12-10): a mail answered in its
/// source steps back as answered while the account's answered switch is on, also with an action or a deadline (only a deletion seen
/// with the read switch on comes first); with that switch off an answered note that would stay open says "answered, task open".
/// Nothing here computes an expected value with a second copy
/// of the rule.
/// </summary>
[TestFixture]
public class NoteStateRuleTests
{
    private const int Combinations = 1600;
    private const int DoneCombinations = 800;
    private const int KeptOpenCombinations = 400;
    private const int SwitchOffCombinations = 100;
    private const int AnsweredSteppedBackCombinations = 90;
    private const int ReadStates = 5;

    [Test]
    public void The_table_covers_every_combination_once_and_knows_every_read_state()
    {
        var all = All().ToList();

        all.Count.ShouldBe(Combinations);
        all.Distinct().Count().ShouldBe(Combinations);
        Enum.GetValues<SourceReadState>().Length.ShouldBe(ReadStates, "A new read state needs its own rows in this table.");
    }

    [Test]
    public void T1_every_done_note_is_done_by_you_whatever_else_is_set()
    {
        var done = All().Where(facts => facts.DoneUtc is not null).ToList();

        done.Count.ShouldBe(DoneCombinations);
        foreach (var facts in done)
        {
            NoteStateRule.Evaluate(facts).ShouldBe(new NoteStateVerdict(NoteState.Done, NoteStateReason.DoneByYou), facts.ToString());
        }
    }

    [Test]
    public void T2_a_note_kept_open_and_not_done_is_open_and_kept_by_you_whatever_the_source_says()
    {
        var kept = All().Where(facts => facts.DoneUtc is null && facts.KeptOpenUtc is not null).ToList();

        kept.Count.ShouldBe(KeptOpenCombinations);
        foreach (var facts in kept)
        {
            NoteStateRule.Evaluate(facts).ShouldBe(new NoteStateVerdict(NoteState.Open, NoteStateReason.KeptOpenByYou), facts.ToString());
        }
    }

    [Test]
    public void T3_with_the_switch_off_a_note_not_answered_is_open_without_reason_whatever_the_source_says()
    {
        var off = All()
            .Where(facts => facts.DoneUtc is null && facts.KeptOpenUtc is null && !facts.StepBackWhenRead && !facts.SourceAnswered)
            .ToList();

        off.Count.ShouldBe(SwitchOffCombinations);
        foreach (var facts in off)
        {
            NoteStateRule.Evaluate(facts).ShouldBe(new NoteStateVerdict(NoteState.Open, null), facts.ToString());
        }
    }

    [TestCase(SourceReadState.Unknown, null, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, null, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, ActionText, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, ActionText, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, Space, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, Space, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, Tab, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, Tab, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, NoBreakSpace, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unknown, NoBreakSpace, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, null, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, null, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, ActionText, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, ActionText, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, Space, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, Space, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, Tab, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, Tab, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, NoBreakSpace, false, NoteState.Open, null)]
    [TestCase(SourceReadState.Unread, NoBreakSpace, true, NoteState.Open, null)]
    [TestCase(SourceReadState.Read, null, false, NoteState.SteppedBack, NoteStateReason.ReadInSource)]
    [TestCase(SourceReadState.Read, null, true, NoteState.Open, NoteStateReason.HeldByDeadline)]
    [TestCase(SourceReadState.Read, ActionText, false, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Read, ActionText, true, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Read, Space, false, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Read, Space, true, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Read, Tab, false, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Read, Tab, true, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Read, NoBreakSpace, false, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Read, NoBreakSpace, true, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Gone, null, false, NoteState.SteppedBack, NoteStateReason.GoneFromInbox)]
    [TestCase(SourceReadState.Gone, null, true, NoteState.Open, NoteStateReason.HeldByDeadline)]
    [TestCase(SourceReadState.Gone, ActionText, false, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Gone, ActionText, true, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Gone, Space, false, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Gone, Space, true, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Gone, Tab, false, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Gone, Tab, true, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Gone, NoBreakSpace, false, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Gone, NoBreakSpace, true, NoteState.Open, NoteStateReason.HeldByAction)]
    [TestCase(SourceReadState.Deleted, null, false, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, null, true, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, ActionText, false, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, ActionText, true, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, Space, false, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, Space, true, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, Tab, false, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, Tab, true, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, NoBreakSpace, false, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Deleted, NoBreakSpace, true, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    public void T4_to_T9_a_note_neither_done_nor_kept_open_follows_the_source_while_the_switch_is_on(
        SourceReadState read, string? action, bool hasDeadline, NoteState state, NoteStateReason? reason)
    {
        var facts = new NoteStateFacts(null, null, read, true, action, hasDeadline ? Due : null);

        NoteStateRule.Evaluate(facts).ShouldBe(new NoteStateVerdict(state, reason));
    }

    [Test]
    public void T10_an_answered_note_steps_back_as_answered_while_its_switch_is_on_also_with_an_action_or_a_deadline_unless_deleted()
    {
        var answered = All()
            .Where(facts => facts.DoneUtc is null && facts.KeptOpenUtc is null && facts.SourceAnswered && facts.StepBackWhenAnswered
                && !(facts.StepBackWhenRead && facts.SourceReadState == SourceReadState.Deleted))
            .ToList();

        answered.Count.ShouldBe(AnsweredSteppedBackCombinations);
        foreach (var facts in answered)
        {
            NoteStateRule.Evaluate(facts).ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.AnsweredInSource), facts.ToString());
        }
    }

    [TestCase(SourceReadState.Unknown, null, false, true, NoteState.Open, NoteStateReason.AnsweredTaskOpen)]
    [TestCase(SourceReadState.Unread, ActionText, false, true, NoteState.Open, NoteStateReason.AnsweredTaskOpen)]
    [TestCase(SourceReadState.Read, ActionText, false, true, NoteState.Open, NoteStateReason.AnsweredTaskOpen)]
    [TestCase(SourceReadState.Read, null, true, true, NoteState.Open, NoteStateReason.AnsweredTaskOpen)]
    [TestCase(SourceReadState.Gone, ActionText, true, true, NoteState.Open, NoteStateReason.AnsweredTaskOpen)]
    [TestCase(SourceReadState.Read, null, false, true, NoteState.SteppedBack, NoteStateReason.ReadInSource)]
    [TestCase(SourceReadState.Gone, null, false, true, NoteState.SteppedBack, NoteStateReason.GoneFromInbox)]
    [TestCase(SourceReadState.Deleted, ActionText, true, true, NoteState.SteppedBack, NoteStateReason.DeletedInSource)]
    [TestCase(SourceReadState.Read, ActionText, false, false, NoteState.Open, NoteStateReason.AnsweredTaskOpen)]
    [TestCase(SourceReadState.Deleted, ActionText, false, false, NoteState.Open, NoteStateReason.AnsweredTaskOpen)]
    public void T11_with_the_answered_switch_off_an_answered_note_the_read_rule_keeps_open_says_answered_and_task_open(
        SourceReadState read, string? action, bool hasDeadline, bool stepBackWhenRead, NoteState state, NoteStateReason? reason)
    {
        var facts = new NoteStateFacts(null, null, read, stepBackWhenRead, action, hasDeadline ? Due : null, true, false);

        NoteStateRule.Evaluate(facts).ShouldBe(new NoteStateVerdict(state, reason));
    }

    [Test]
    public void Kept_open_and_done_still_beat_an_answered_mail_and_a_deleted_one_beats_it_while_the_read_switch_is_on()
    {
        NoteStateRule.Evaluate(new NoteStateFacts(null, Marked, SourceReadState.Read, true, ActionText, Due, true, true))
            .ShouldBe(new NoteStateVerdict(NoteState.Open, NoteStateReason.KeptOpenByYou));
        NoteStateRule.Evaluate(new NoteStateFacts(Marked, null, SourceReadState.Read, true, null, null, true, true))
            .ShouldBe(new NoteStateVerdict(NoteState.Done, NoteStateReason.DoneByYou));
        NoteStateRule.Evaluate(new NoteStateFacts(null, null, SourceReadState.Deleted, true, null, null, true, true))
            .ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.DeletedInSource));
        NoteStateRule.Evaluate(new NoteStateFacts(null, null, SourceReadState.Unread, false, ActionText, Due, true, true))
            .ShouldBe(new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.AnsweredInSource));
    }

    [TestCase(SourceReadState.Deleted, ActionText, true)]
    [TestCase(SourceReadState.Deleted, null, false)]
    public void Kept_open_and_done_still_beat_a_deletion_in_the_source(SourceReadState read, string? action, bool hasDeadline)
    {
        var deadline = hasDeadline ? Due : (DateOnly?)null;

        NoteStateRule.Evaluate(new NoteStateFacts(null, Marked, read, true, action, deadline))
            .ShouldBe(new NoteStateVerdict(NoteState.Open, NoteStateReason.KeptOpenByYou));
        NoteStateRule.Evaluate(new NoteStateFacts(Marked, null, read, true, action, deadline))
            .ShouldBe(new NoteStateVerdict(NoteState.Done, NoteStateReason.DoneByYou));
        NoteStateRule.Evaluate(new NoteStateFacts(null, null, read, false, action, deadline))
            .ShouldBe(new NoteStateVerdict(NoteState.Open, null));
    }
}
