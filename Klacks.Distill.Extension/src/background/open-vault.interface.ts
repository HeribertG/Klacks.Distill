// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { DeviceVaultView } from '../api/device-vault-view.interface.js';
import type { VaultApiPort } from '../api/vault-api-port.interface.js';

export interface OpenVault {
  api: VaultApiPort;
  view: DeviceVaultView;
  rawKey: Uint8Array;
}
