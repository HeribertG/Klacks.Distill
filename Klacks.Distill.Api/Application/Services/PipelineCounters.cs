// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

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

    internal bool ProviderDown { get; set; }

    internal PipelineRunResult ToResult() =>
        new(Fetched, Distilled, Bulk, Failed, Deferred, SkippedForBudget, SkippedNoLlm, LlmUnavailable, BulkPromoted, BulkUnchecked);
}
