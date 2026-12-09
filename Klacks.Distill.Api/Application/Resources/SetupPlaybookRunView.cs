// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The run of a setup playbook as the guide's bubble shows it, in one language. It names no address, no host the owner typed and no
/// credential; the only account it refers to is the id of the mailbox whose sign-in is halted, which the release route needs.
/// </summary>
/// <param name="Kind">The source kind the run sets up, as its name</param>
/// <param name="PlaybookKey">The key of the playbook the run is in</param>
/// <param name="Name">The playbook's name</param>
/// <param name="Prepare">What the owner has ready</param>
/// <param name="Step">The current step; null when the run is finished</param>
/// <param name="NextTitle">The title of the step after the current one; null on the last step</param>
/// <param name="StepNumber">The position of the current step, counted from one</param>
/// <param name="StepCount">The number of steps of the playbook</param>
/// <param name="Finished">True when every step is done</param>
/// <param name="Picks">The provider playbooks the owner can pick now</param>
/// <param name="Failure">The last failure of the current step; null when there is none</param>
/// <param name="Halted">True while the sign-in of a mailbox of this run is halted after three rejected passwords</param>
/// <param name="HaltedAccountId">The mailbox the halt belongs to, also after its release until the step ends; null otherwise</param>
/// <param name="Fallback">The handover of the current step to the free AI; null when the playbook did not hand over</param>
public sealed record SetupPlaybookRunView(
    string Kind,
    string PlaybookKey,
    string Name,
    IReadOnlyList<string> Prepare,
    SetupPlaybookStepView? Step,
    string? NextTitle,
    int StepNumber,
    int StepCount,
    bool Finished,
    IReadOnlyList<SetupPlaybookPickView> Picks,
    SetupPlaybookFailureView? Failure,
    bool Halted,
    Guid? HaltedAccountId,
    SetupPlaybookFallbackView? Fallback);
