// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// One step of a setup playbook as get_setup_playbook reports it, in English. Its string form shows no member.
/// </summary>
/// <param name="Id">The step's id inside its playbook</param>
/// <param name="Title">The short name of the step</param>
/// <param name="Text">What the owner does in this step</param>
/// <param name="Why">Why the step is there</param>
public sealed record AssistantSetupPlaybookStep(string Id, string Title, string Text, string Why)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
