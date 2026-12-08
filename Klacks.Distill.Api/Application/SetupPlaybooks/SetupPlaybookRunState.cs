// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Where the run of a setup playbook stands, as a copy that cannot change the run.
/// </summary>
/// <param name="Playbook">The playbook the run is in</param>
/// <param name="StepId">The id of the step the owner sees now; null when the run is finished</param>
/// <param name="RecentErrors">The last errors of the run, oldest first</param>
public sealed record SetupPlaybookRunState(SetupPlaybook Playbook, string? StepId, IReadOnlyList<string> RecentErrors);
