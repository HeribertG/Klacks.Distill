// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Splits the counters of a pass into those with a value (shown with an explanation) and those at zero (folded away), each
 * in the fixed order of the page.
 * @param counters - The counters of a completed pass
 */
import { PIPELINE_COUNTER_ORDER } from '../constants/pipeline-counter-order.constants';
import { CounterGroups } from '../models/pipeline/counter-groups.interface';
import { CounterRow } from '../models/pipeline/counter-row.interface';
import { PipelineCounters } from '../models/pipeline/pipeline-counters.interface';

export function groupCounters(counters: PipelineCounters): CounterGroups {
  const rows: readonly CounterRow[] = PIPELINE_COUNTER_ORDER.map((name) => ({ name, value: counters[name] }));
  return { active: rows.filter((row) => row.value > 0), zero: rows.filter((row) => row.value === 0) };
}
