// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { WrappedVaultKey } from './wrapped-vault-key.interface.js';

export interface CreatedVault {
  rawKey: Uint8Array;
  wrapped: WrappedVaultKey;
}
