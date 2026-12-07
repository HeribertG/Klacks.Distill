// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { EncryptedEntry } from '../crypto/encrypted-entry.interface.js';

export interface DeviceVaultEntry {
  id: string;
  serviceKey: string;
  version: number;
  encrypted: EncryptedEntry | null;
}
