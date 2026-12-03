// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PIPELINE_COUNTER_ORDER } from '../constants/pipeline-counter-order.constants';
import { PipelineCounters } from '../models/pipeline/pipeline-counters.interface';
import { groupCounters } from './counter-groups.helper';

const ZEROS: PipelineCounters = {
  fetched: 0,
  distilled: 0,
  bulk: 0,
  failed: 0,
  deferred: 0,
  skippedForBudget: 0,
  skippedNoLlm: 0,
  llmUnavailable: 0,
  bulkPromoted: 0,
  bulkUnchecked: 0,
  bulkRechecked: 0,
  bulkRecheckPromoted: 0,
  bulkRecheckGivenUp: 0,
  bulkRecheckGone: 0,
  notified: 0,
  notesPurged: 0,
  referencesRemoved: 0,
  referencesBared: 0,
};

describe('groupCounters', () => {
  it('knows all eighteen counters of the API exactly once', () => {
    expect([...PIPELINE_COUNTER_ORDER].sort()).toEqual(Object.keys(ZEROS).sort());
  });

  it('puts the counters with a value into "active", in the fixed order, and folds the rest into "zero"', () => {
    const groups = groupCounters({ ...ZEROS, deferred: 2, fetched: 5, distilled: 3 });

    expect(groups.active).toEqual([
      { name: 'fetched', value: 5 },
      { name: 'distilled', value: 3 },
      { name: 'deferred', value: 2 },
    ]);
    expect(groups.zero).toHaveLength(15);
    expect(groups.zero.every((row) => row.value === 0)).toBe(true);
  });

  it('has no active counter when nothing happened', () => {
    const groups = groupCounters(ZEROS);

    expect(groups.active).toEqual([]);
    expect(groups.zero).toHaveLength(18);
  });

  it('puts the notes made without AI right after the summarised ones', () => {
    const groups = groupCounters({ ...ZEROS, distilled: 2, notified: 3, bulk: 1 });

    expect(groups.active.map((row) => row.name)).toEqual(['distilled', 'notified', 'bulk']);
  });
});
