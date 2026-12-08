// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// One setup playbook: what the owner has ready, the steps in their order, the known stumbles and the facts behind the texts.
/// </summary>
/// <param name="Key">The playbook's key, which is also its file name</param>
/// <param name="Kind">The source kind the playbook sets up</param>
/// <param name="Provider">The provider's short name; null for the default playbook of the kind</param>
/// <param name="ProviderNames">The provider names of the mailbox proposal that choose this playbook</param>
/// <param name="Domains">Mail domains that choose this playbook when the proposal names no provider</param>
/// <param name="Pickable">Whether the owner can pick the playbook when the address did not choose one</param>
/// <param name="Name">The name shown to the owner</param>
/// <param name="Prepare">What the owner has ready before the first step</param>
/// <param name="Steps">The steps in their order</param>
/// <param name="Stumbles">Provider-specific explanations of error codes</param>
/// <param name="Facts">The claims about the provider the texts rely on</param>
/// <param name="SignInOffStep">The step shown in place of the step that ends on the same signal while the Microsoft sign-in is switched
/// off on the installation, so no text promises a code that cannot come; null for a playbook without a Microsoft sign-in</param>
public sealed record SetupPlaybook(
    string Key,
    SourceKind Kind,
    string? Provider,
    IReadOnlyList<string> ProviderNames,
    IReadOnlyList<string> Domains,
    bool Pickable,
    SetupPlaybookText Name,
    IReadOnlyList<SetupPlaybookText> Prepare,
    IReadOnlyList<SetupPlaybookStep> Steps,
    IReadOnlyList<SetupPlaybookStumble> Stumbles,
    IReadOnlyList<SetupPlaybookFact> Facts,
    SetupPlaybookStep? SignInOffStep = null)
{
    public SetupPlaybookStep StepShown(SetupPlaybookStep step, bool microsoftSignInOn) =>
        !microsoftSignInOn && SignInOffStep is { } off && off.DoneOn == step.DoneOn ? off : step;
}
