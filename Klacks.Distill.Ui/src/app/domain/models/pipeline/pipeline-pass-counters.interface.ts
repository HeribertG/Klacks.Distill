// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ModelGateCause } from './model-gate-cause.type';
import { PipelineCounters } from './pipeline-counters.interface';

export interface PipelinePassCounters extends PipelineCounters {
  readonly modelGateCause: ModelGateCause | null;
}
