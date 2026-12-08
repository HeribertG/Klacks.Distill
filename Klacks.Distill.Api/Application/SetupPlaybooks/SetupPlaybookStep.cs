// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// One step of a setup playbook.
/// </summary>
/// <param name="Id">The step's id, unique inside its playbook</param>
/// <param name="DoneOn">The signal that ends the step</param>
/// <param name="Title">The short name of the step</param>
/// <param name="Text">What the owner does in this step</param>
/// <param name="Why">Why the step is there</param>
public sealed record SetupPlaybookStep(string Id, SetupSignalKind DoneOn, SetupPlaybookText Title, SetupPlaybookText Text, SetupPlaybookText Why);
