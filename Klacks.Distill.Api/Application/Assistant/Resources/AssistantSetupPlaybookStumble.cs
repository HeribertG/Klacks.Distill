// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// A known stumble of a setup playbook as get_setup_playbook reports it, in English. Its string form shows no member.
/// </summary>
/// <param name="Error">The error, written as the enum type and its value with a dot between them (not called a code: a record member
/// whose name ends in "Code" counts as a secret)</param>
/// <param name="Explanation">What happened, in plain words</param>
/// <param name="NextStep">What the owner does next</param>
public sealed record AssistantSetupPlaybookStumble(string Error, string Explanation, string NextStep)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
