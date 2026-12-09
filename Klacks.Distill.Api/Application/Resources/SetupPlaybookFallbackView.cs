// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The handover of the current step to the free AI, as the guide's bubble needs it.
/// </summary>
/// <param name="Reason">Why the playbook hands over, as the name of the reason</param>
/// <param name="Serial">Counts the handovers of this run from one, so the page asks the assistant once per handover</param>
/// <param name="Pending">True until the assistant took the handover</param>
public sealed record SetupPlaybookFallbackView(string Reason, int Serial, bool Pending);
