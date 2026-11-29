// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Counters and shared state of one pass: whether no further model call is made in this pass (<see cref="ProviderDown"/>: the
/// provider is down, or the token usage cannot be stored, then <see cref="ModelGateCause"/> says so), and which references were stored
/// as unchecked bulk in this pass (they are not checked a second time in the same pass).
/// </summary>
internal sealed class PipelineCounters
{
    internal int Fetched { get; set; }

    internal int Distilled { get; set; }

    internal int Bulk { get; set; }

    internal int Failed { get; set; }

    internal int Deferred { get; set; }

    internal int SkippedForBudget { get; set; }

    internal int SkippedNoLlm { get; set; }

    internal int LlmUnavailable { get; set; }

    internal int BulkPromoted { get; set; }

    internal int BulkUnchecked { get; set; }

    internal int BulkRechecked { get; set; }

    internal int BulkRecheckPromoted { get; set; }

    internal int BulkRecheckGivenUp { get; set; }

    internal int BulkRecheckGone { get; set; }

    internal int Notified { get; set; }

    internal int ServiceWarnings { get; set; }

    internal int ServiceUnverified { get; set; }

    internal bool ProviderDown { get; set; }

    internal string? ModelGateCause { get; set; }

    internal HashSet<Guid> StoredUncheckedThisPass { get; } = [];

    internal PipelineRunResult ToResult() =>
        new(Fetched, Distilled, Bulk, Failed, Deferred, SkippedForBudget, SkippedNoLlm, LlmUnavailable, BulkPromoted, BulkUnchecked,
            BulkRechecked, BulkRecheckPromoted, BulkRecheckGivenUp, BulkRecheckGone, Notified, ModelGateCause,
            ServiceWarnings: ServiceWarnings, ServiceUnverified: ServiceUnverified);
}
