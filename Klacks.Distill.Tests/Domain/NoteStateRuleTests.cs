// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;
using static Klacks.Distill.Tests.Domain.NoteStateCombinations;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The truth table of the note state (plan 1j-A, "The state table"). Rows T4–T8 are written out with their expected result; T1–T3
/// have one fixed expected result each over all their combinations. Nothing here computes an expected value with a second copy
/// of the rule.
/// </summary>
[TestFixture]
public class NoteStateRuleTests
{
    private const int Combinations = 320;
    private const int DoneCombinations = 160;
    private const int KeptOpenCombinations = 80;
    private const int SwitchOffCombinations = 40;
    private const int ReadStates = 4;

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
    public void T3_with_the_switch_off_a_note_is_open_without_reason_whatever_the_source_says()
    {
        var off = All().Where(facts => facts.DoneUtc is null && facts.KeptOpenUtc is null && !facts.StepBackWhenRead).ToList();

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
    public void T4_to_T8_a_note_neither_done_nor_kept_open_follows_the_source_while_the_switch_is_on(
        SourceReadState read, string? action, bool hasDeadline, NoteState state, NoteStateReason? reason)
    {
        var facts = new NoteStateFacts(null, null, read, true, action, hasDeadline ? Due : null);

        NoteStateRule.Evaluate(facts).ShouldBe(new NoteStateVerdict(state, reason));
    }
}
