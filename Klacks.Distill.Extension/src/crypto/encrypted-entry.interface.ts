// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface EncryptedEntry {
  iv: Uint8Array;
  ciphertext: Uint8Array;
}
