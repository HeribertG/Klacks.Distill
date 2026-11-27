// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PipelineCounters } from './pipeline-counters.interface';

export interface CounterRow {
  readonly name: keyof PipelineCounters;
  readonly value: number;
}
