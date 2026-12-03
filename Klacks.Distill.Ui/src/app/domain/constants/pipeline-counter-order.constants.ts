// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PipelineCounters } from '../models/pipeline/pipeline-counters.interface';

export const PIPELINE_COUNTER_ORDER: readonly (keyof PipelineCounters)[] = [
  'fetched',
  'distilled',
  'notified',
  'bulk',
  'bulkPromoted',
  'bulkUnchecked',
  'failed',
  'deferred',
  'skippedForBudget',
  'skippedNoLlm',
  'llmUnavailable',
  'bulkRechecked',
  'bulkRecheckPromoted',
  'bulkRecheckGivenUp',
  'bulkRecheckGone',
  'notesPurged',
  'referencesRemoved',
  'referencesBared',
];
