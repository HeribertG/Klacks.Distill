// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { EncryptedEntry } from '../crypto/encrypted-entry.interface.js';
import type { WrappedVaultKey } from '../crypto/wrapped-vault-key.interface.js';
import type { DeviceVaultView } from './device-vault-view.interface.js';
import type { PairingResult } from './pairing-result.interface.js';

export interface VaultApiPort {
  pair(code: string, deviceName: string): Promise<PairingResult>;
  getVault(): Promise<DeviceVaultView>;
  setKey(expectedKeyVersion: number, wrapped: WrappedVaultKey): Promise<void>;
  reserveEntry(serviceKey: string): Promise<string>;
  storeEntry(id: string, version: number, encrypted: EncryptedEntry): Promise<void>;
  deleteEntry(id: string): Promise<void>;
}
