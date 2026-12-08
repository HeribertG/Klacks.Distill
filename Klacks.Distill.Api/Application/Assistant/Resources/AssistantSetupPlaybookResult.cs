// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The result of get_setup_playbook: one setup playbook in English, and, when it is the playbook the owner is in, the current step and
/// the last errors. It names no account, no address, no host the owner typed and no credential. Its string form shows only whether a run is active.
/// </summary>
/// <param name="RunActive">True when this is the playbook the owner is in right now</param>
/// <param name="Playbook">The playbook's key; null when no playbook was asked for and the owner is in none</param>
/// <param name="Kind">The source kind the playbook sets up, as its name</param>
/// <param name="Name">The playbook's name</param>
/// <param name="Prepare">What the owner has ready</param>
/// <param name="Steps">The steps in their order, as the owner sees them now</param>
/// <param name="CurrentStep">The id of the step the owner is in; null without a run or when the run is finished</param>
/// <param name="LastErrors">The last errors of the run, oldest first, written like <see cref="AssistantSetupPlaybookStumble.Error"/></param>
/// <param name="Stumbles">The known stumbles of the playbook</param>
/// <param name="Facts">The claims about the provider with their source</param>
/// <param name="Available">The keys of all playbooks</param>
public sealed record AssistantSetupPlaybookResult(
    bool RunActive,
    string? Playbook,
    string? Kind,
    string? Name,
    IReadOnlyList<string> Prepare,
    IReadOnlyList<AssistantSetupPlaybookStep> Steps,
    string? CurrentStep,
    IReadOnlyList<string> LastErrors,
    IReadOnlyList<AssistantSetupPlaybookStumble> Stumbles,
    IReadOnlyList<AssistantSetupPlaybookFact> Facts,
    IReadOnlyList<string> Available)
{
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(RunActive)).Append(Assignment).Append(RunActive);
        return true;
    }
}
