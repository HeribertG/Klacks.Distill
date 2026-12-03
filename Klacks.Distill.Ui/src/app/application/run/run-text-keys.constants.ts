// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ModelGateCause } from '../../domain/models/pipeline/model-gate-cause.type';
import { PipelineCounters } from '../../domain/models/pipeline/pipeline-counters.interface';
import { PipelineOutcome } from '../../domain/models/pipeline/pipeline-outcome.type';

export const ALREADY_RUNNING_NOTICE_KEY = 'run.notice.running';
export const NO_RESULT_KEY = 'run.result.none';

export const OUTCOME_KEYS: Readonly<Record<PipelineOutcome, string>> = {
  Completed: 'run.outcome.completed',
  Failed: 'run.outcome.failed',
  Cancelled: 'run.outcome.cancelled',
};

export const RESULT_KEYS: Readonly<Record<PipelineOutcome, string>> = {
  Completed: 'run.result.completed',
  Failed: 'run.result.failed',
  Cancelled: 'run.result.cancelled',
};

export const MODEL_GATE_CAUSE_KEYS: Readonly<Record<ModelGateCause, string>> = {
  UsageNotRecordable: 'run.last.model-gate.usage-not-recordable',
};

export const COUNTER_KEYS: Readonly<Record<keyof PipelineCounters, string>> = {
  fetched: 'counters.fetched',
  distilled: 'counters.distilled',
  bulk: 'counters.bulk',
  failed: 'counters.failed',
  deferred: 'counters.deferred',
  skippedForBudget: 'counters.skipped-for-budget',
  skippedNoLlm: 'counters.skipped-no-llm',
  llmUnavailable: 'counters.llm-unavailable',
  bulkPromoted: 'counters.bulk-promoted',
  bulkUnchecked: 'counters.bulk-unchecked',
  bulkRechecked: 'counters.bulk-rechecked',
  bulkRecheckPromoted: 'counters.bulk-recheck-promoted',
  bulkRecheckGivenUp: 'counters.bulk-recheck-given-up',
  bulkRecheckGone: 'counters.bulk-recheck-gone',
  notified: 'counters.notified',
  notesPurged: 'counters.notes-purged',
  referencesRemoved: 'counters.references-removed',
  referencesBared: 'counters.references-bared',
};

export const COUNTER_EXPLAIN_KEYS: Readonly<Record<keyof PipelineCounters, string>> = {
  fetched: 'counters.explain.fetched',
  distilled: 'counters.explain.distilled',
  bulk: 'counters.explain.bulk',
  failed: 'counters.explain.failed',
  deferred: 'counters.explain.deferred',
  skippedForBudget: 'counters.explain.skipped-for-budget',
  skippedNoLlm: 'counters.explain.skipped-no-llm',
  llmUnavailable: 'counters.explain.llm-unavailable',
  bulkPromoted: 'counters.explain.bulk-promoted',
  bulkUnchecked: 'counters.explain.bulk-unchecked',
  bulkRechecked: 'counters.explain.bulk-rechecked',
  bulkRecheckPromoted: 'counters.explain.bulk-recheck-promoted',
  bulkRecheckGivenUp: 'counters.explain.bulk-recheck-given-up',
  bulkRecheckGone: 'counters.explain.bulk-recheck-gone',
  notified: 'counters.explain.notified',
  notesPurged: 'counters.explain.notes-purged',
  referencesRemoved: 'counters.explain.references-removed',
  referencesBared: 'counters.explain.references-bared',
};
