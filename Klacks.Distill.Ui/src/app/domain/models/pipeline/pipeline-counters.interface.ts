// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PipelineCounters {
  readonly fetched: number;
  readonly distilled: number;
  readonly bulk: number;
  readonly failed: number;
  readonly deferred: number;
  readonly skippedForBudget: number;
  readonly skippedNoLlm: number;
  readonly llmUnavailable: number;
  readonly bulkPromoted: number;
  readonly bulkUnchecked: number;
  readonly bulkRechecked: number;
  readonly bulkRecheckPromoted: number;
  readonly bulkRecheckGivenUp: number;
  readonly bulkRecheckGone: number;
  readonly notified: number;
  readonly notesPurged: number;
  readonly referencesRemoved: number;
  readonly referencesBared: number;
}
