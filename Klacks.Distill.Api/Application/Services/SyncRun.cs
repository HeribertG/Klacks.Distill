// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// State of one model update that spans the providers.
/// </summary>
/// <param name="budget">The daily token budget, read once for the update</param>
/// <param name="takenModelIds">Every stored model id, and the ids this update stored</param>
internal sealed class SyncRun(int budget, HashSet<string> takenModelIds)
{
    internal int Budget { get; } = budget;

    internal HashSet<string> TakenModelIds { get; } = takenModelIds;

    internal bool BudgetUsedUp { get; set; }
}
