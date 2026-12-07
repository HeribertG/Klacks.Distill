// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { VaultState } from './vault-state.type.js';

export interface VaultStatus {
  state: VaultState;
  distillOrigin: string | null;
  initialized: boolean | null;
  backoffMs: number;
}
