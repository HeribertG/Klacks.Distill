// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PipelineOutcome } from './pipeline-outcome.type';
import { PipelinePassCounters } from './pipeline-pass-counters.interface';

export interface PipelineLastPass {
  readonly startedUtc: string;
  readonly finishedUtc: string;
  readonly outcome: PipelineOutcome;
  readonly counters: PipelinePassCounters | null;
}
