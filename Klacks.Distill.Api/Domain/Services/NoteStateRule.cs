// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one rule for the state of a note (design D3, owner decision of 2026-11-28). Done wins. A note kept open stays open. A note whose
/// mail the owner deleted in its source (found in the trash) steps back when its account's switch is on, also with an expected action
/// or a deadline: deleting is being finished (owner decision of 2026-12-08, which revises "reading is not doing" for deletion only).
/// A note read or gone (moved) in its source steps back when its account's switch is on, unless it is held by an expected action or a
/// deadline (reading is not doing). The same rule holds for a Telegram or Slack note (feature F37), whose source only ever says read,
/// unread or answered. A note whose mail the owner answered in its source steps back when its account's switch for
/// answered mail is on, also with an expected action or a deadline (owner decision of 2026-12-10: answering counts as done); with that
/// switch off an answered note that the read rule leaves open says so (<see cref="NoteStateReason.AnsweredTaskOpen"/>). Everything else
/// is open. "Held" is literal: any expected action that is not null holds the note, also white space,
/// so the SQL mirror in <c>NoteRowQuery</c> can say exactly the same; <c>NoteStateSqlAgreementTests</c> pins both to one table.
/// </summary>
public static class NoteStateRule
{
    public static NoteStateVerdict Evaluate(NoteStateFacts facts)
    {
        if (facts.DoneUtc is not null)
        {
            return new NoteStateVerdict(NoteState.Done, NoteStateReason.DoneByYou);
        }

        if (facts.KeptOpenUtc is not null)
        {
            return new NoteStateVerdict(NoteState.Open, NoteStateReason.KeptOpenByYou);
        }

        if (facts.StepBackWhenRead && facts.SourceReadState == SourceReadState.Deleted)
        {
            return new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.DeletedInSource);
        }

        if (facts.StepBackWhenAnswered && facts.SourceAnswered)
        {
            return new NoteStateVerdict(NoteState.SteppedBack, NoteStateReason.AnsweredInSource);
        }

        var readThere = facts.StepBackWhenRead && (facts.SourceReadState is SourceReadState.Read or SourceReadState.Gone);
        if (!readThere)
        {
            return OpenUnlessAnswered(facts, null);
        }

        if (facts.ExpectedAction is not null)
        {
            return OpenUnlessAnswered(facts, NoteStateReason.HeldByAction);
        }

        if (facts.Deadline is not null)
        {
            return OpenUnlessAnswered(facts, NoteStateReason.HeldByDeadline);
        }

        return new NoteStateVerdict(
            NoteState.SteppedBack,
            facts.SourceReadState == SourceReadState.Gone ? NoteStateReason.GoneFromInbox : NoteStateReason.ReadInSource);
    }

    private static NoteStateVerdict OpenUnlessAnswered(NoteStateFacts facts, NoteStateReason? reason) =>
        new(NoteState.Open, facts.SourceAnswered ? NoteStateReason.AnsweredTaskOpen : reason);
}
