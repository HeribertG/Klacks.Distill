// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { KdfParameters } from './kdf-parameters.interface.js';

export interface WrappedVaultKey {
  kdf: KdfParameters;
  wrapIv: Uint8Array;
  wrappedKey: Uint8Array;
}
