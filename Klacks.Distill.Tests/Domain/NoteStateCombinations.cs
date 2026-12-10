// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// Every combination of the note-state facts: done, kept open, read state, expected action (null, a text and three kinds of white
/// space), deadline, the account's read switch, the answered flag and the account's answered switch. 2 × 2 × 5 × 5 × 2 × 2 × 2 × 2 = 1600.
/// </summary>
internal static class NoteStateCombinations
{
    internal const string ActionText = "Antworten";
    internal const string Space = " ";
    internal const string Tab = "\t";
    internal const string NoBreakSpace = " ";

    internal static readonly DateTime Marked = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);
    internal static readonly DateOnly Due = new(2026, 12, 1);

    private static readonly string?[] Actions = [null, ActionText, Space, Tab, NoBreakSpace];
    private static readonly DateTime?[] Times = [null, Marked];
    private static readonly DateOnly?[] Deadlines = [null, Due];
    private static readonly bool[] Switches = [true, false];
    private static readonly bool[] Flags = [false, true];

    internal static IEnumerable<NoteStateFacts> All()
    {
        foreach (var done in Times)
        foreach (var kept in Times)
        foreach (var read in Enum.GetValues<SourceReadState>())
        foreach (var action in Actions)
        foreach (var deadline in Deadlines)
        foreach (var stepBack in Switches)
        foreach (var answered in Flags)
        foreach (var stepBackAnswered in Switches)
        {
            yield return new NoteStateFacts(done, kept, read, stepBack, action, deadline, answered, stepBackAnswered);
        }
    }
}
