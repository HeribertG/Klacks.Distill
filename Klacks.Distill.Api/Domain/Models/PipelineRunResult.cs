// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

public sealed record PipelineRunResult(
    int Fetched,
    int Distilled,
    int Bulk,
    int Failed,
    int Deferred,
    int SkippedForBudget,
    int SkippedNoLlm,
    int LlmUnavailable,
    int BulkPromoted,
    int BulkUnchecked);
