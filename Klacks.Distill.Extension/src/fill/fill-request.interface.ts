// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { FillMode } from './fill-mode.type.js';

export interface FillRequest {
  expectedOrigin: string;
  username: string;
  password: string;
  mode: FillMode;
  usernameStepPath: string | null;
  dryRun: boolean;
  waitMs: number;
  pollMs: number;
}
