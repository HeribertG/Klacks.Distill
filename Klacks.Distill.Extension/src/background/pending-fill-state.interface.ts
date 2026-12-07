// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { FillMode } from '../fill/fill-mode.type.js';

export interface PendingFillState {
  tabId: number;
  expectedOrigin: string;
  entryId: string;
  deadline: number;
  stage: FillMode;
}
