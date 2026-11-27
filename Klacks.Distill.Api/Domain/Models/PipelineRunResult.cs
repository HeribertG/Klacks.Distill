// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Counters of one pipeline pass. The four BulkRecheck counters are about bulk mail stored earlier without a pre-check verdict; a
/// stored message that is read again from the mailbox is not counted in <see cref="Fetched"/>, and a note made from it is counted in
/// <see cref="BulkRecheckPromoted"/>, not in <see cref="Distilled"/>.
/// </summary>
/// <param name="BulkRechecked">Stored unchecked bulk messages whose pre-check (sender and subject only) was run again in this pass</param>
/// <param name="BulkRecheckPromoted">Of those, the ones that were read again from the mailbox and became a note</param>
/// <param name="BulkRecheckGivenUp">Stored bulk messages marked checked because the pre-check gave no usable answer in its last try</param>
/// <param name="BulkRecheckGone">Stored bulk messages marked checked because they are no longer in the mailbox or the folder changed</param>
/// <param name="Notified">Notes made without AI (a source or message in NotifyOnly): fixed template, optional preview, no model</param>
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
    int BulkUnchecked,
    int BulkRechecked,
    int BulkRecheckPromoted,
    int BulkRecheckGivenUp,
    int BulkRecheckGone,
    int Notified = 0);
