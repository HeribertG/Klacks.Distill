// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { WrappedVaultKey } from '../crypto/wrapped-vault-key.interface.js';
import type { DeviceVaultEntry } from './device-vault-entry.interface.js';

export interface DeviceVaultView {
  vaultId: string;
  initialized: boolean;
  keyVersion: number;
  wrapped: WrappedVaultKey | null;
  entries: DeviceVaultEntry[];
}
