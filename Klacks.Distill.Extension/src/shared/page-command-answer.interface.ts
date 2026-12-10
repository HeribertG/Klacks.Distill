// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { TabFillOutcome } from '../fill/tab-fill-outcome.type.js';
import type { EntrySummary } from './entry-summary.interface.js';
import type { VaultStatus } from './vault-status.interface.js';

export interface PageCommandAnswer {
  ok: boolean;
  error?: string;
  retryAfterMs?: number;
  durationMs?: number;
  status?: VaultStatus;
  entries?: EntrySummary[];
  password?: string;
  outcome?: TabFillOutcome;
}
