// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// A claim about a provider that a setup playbook relies on, as get_setup_playbook reports it. Its string form shows only whether the claim is verified.
/// </summary>
/// <param name="Claim">The claim, in English</param>
/// <param name="Source">The page the claim comes from</param>
/// <param name="Checked">The day the source was read, as an ISO date</param>
/// <param name="Verified">False when the claim was not read on the provider's own page; the assistant then does not state it as certain</param>
public sealed record AssistantSetupPlaybookFact(string Claim, string Source, string Checked, bool Verified)
{
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Verified)).Append(Assignment).Append(Verified);
        return true;
    }
}
