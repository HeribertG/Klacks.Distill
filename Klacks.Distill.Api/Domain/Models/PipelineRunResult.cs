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
/// <param name="ModelGateCause">Null, or why the pass made no further model call although a model was usable:
/// <c>UsageNotRecordable</c> (the token usage could not be stored several times in a row; the messages behind it were counted in
/// <see cref="LlmUnavailable"/> and wait as pending)</param>
/// <param name="NotesPurged">Notes deleted by the retention purge at the end of the pass (0 while the purge is off)</param>
/// <param name="ReferencesRemoved">References deleted by the purge with their notes</param>
/// <param name="ReferencesBared">Mail references the purge kept as bare ones (ids and times only) until the mailbox position passes them</param>
/// <param name="ServiceWarnings">Warning notes written for mails whose own provider's check says they do not come from the service they claim (no model call)</param>
/// <param name="ServiceUnverified">New mail references that claim a known service but got no usable verdict of the account's provider: noted as ordinary mail</param>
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
    int Notified = 0,
    string? ModelGateCause = null,
    int NotesPurged = 0,
    int ReferencesRemoved = 0,
    int ReferencesBared = 0,
    int ServiceWarnings = 0,
    int ServiceUnverified = 0);
