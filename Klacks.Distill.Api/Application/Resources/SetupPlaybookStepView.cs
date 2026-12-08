// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One step of a setup playbook in the owner's language.
/// </summary>
/// <param name="Id">The step's id inside its playbook</param>
/// <param name="Title">The short name of the step</param>
/// <param name="Text">What the owner does in this step</param>
/// <param name="Why">Why the step is there</param>
public sealed record SetupPlaybookStepView(string Id, string Title, string Text, string Why);
