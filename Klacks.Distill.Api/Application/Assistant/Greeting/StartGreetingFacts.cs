// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// The numbers a greeting is made of, counted over what the assistant may see (notes excluded from AI and notes of notify-only
/// accounts are not in them). Only numbers and yes/no facts: no name, account, sender, subject or note text.
/// </summary>
/// <param name="NewNotes">Open notes received since the mark of the owner's last look</param>
/// <param name="OpenNotes">Open notes</param>
/// <param name="DueToday">Open notes whose deadline is today</param>
/// <param name="DueTomorrow">Open notes whose deadline is tomorrow</param>
/// <param name="Overdue">Open notes whose deadline lies before today</param>
/// <param name="Urgent">Open notes of high importance</param>
/// <param name="FailingAccounts">How many fetch failures the owner notifications hold open and due</param>
/// <param name="SignInLost">True while an account needs a new sign-in</param>
/// <param name="FirstStep">The first setup step a fresh installation still lacks (then the greeting is a welcome), or the reminder of the channel setup guide; None otherwise</param>
public sealed record StartGreetingFacts(
    int NewNotes,
    int OpenNotes,
    int DueToday,
    int DueTomorrow,
    int Overdue,
    int Urgent,
    int FailingAccounts,
    bool SignInLost,
    StartGreetingFirstStep FirstStep = StartGreetingFirstStep.None)
{
    public static StartGreetingFacts None { get; } = new(0, 0, 0, 0, 0, 0, 0, false);
}
