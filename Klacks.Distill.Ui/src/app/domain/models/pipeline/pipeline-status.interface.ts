// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PipelineLastPass } from './pipeline-last-pass.interface';

export interface PipelineStatus {
  readonly running: boolean;
  readonly runningSinceUtc: string | null;
  readonly lastPass: PipelineLastPass | null;
  readonly pollingEnabled: boolean;
  readonly pollIntervalMinutes: number;
}
