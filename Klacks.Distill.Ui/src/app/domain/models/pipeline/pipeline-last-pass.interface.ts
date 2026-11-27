// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PipelineCounters } from './pipeline-counters.interface';
import { PipelineOutcome } from './pipeline-outcome.type';

export interface PipelineLastPass {
  readonly startedUtc: string;
  readonly finishedUtc: string;
  readonly outcome: PipelineOutcome;
  readonly counters: PipelineCounters | null;
}
