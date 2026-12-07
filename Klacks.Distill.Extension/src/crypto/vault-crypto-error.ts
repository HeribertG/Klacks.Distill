// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one error type of the vault cryptography. It carries a fixed code as its message and never the password, a key, a plaintext or
 * the underlying WebCrypto message.
 * @param code - What failed (rejected derivation parameters, unlock, entry decryption, invalid entry, invalid AAD field)
 */
import type { VaultCryptoErrorCode } from './vault-crypto-error-code.type.js';

export class VaultCryptoError extends Error {
  constructor(readonly code: VaultCryptoErrorCode) {
    super(code);
    this.name = 'VaultCryptoError';
  }
}
