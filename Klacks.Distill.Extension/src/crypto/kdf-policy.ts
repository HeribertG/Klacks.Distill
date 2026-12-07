// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The allow-list of the key derivation, checked before every derivation: only PBKDF2-SHA256, an integer iteration count from the floor
 * to the ceiling and a salt of exactly the fixed length. Parameters from the server are untrusted; anything else is refused before any
 * WebCrypto call, so a hostile server cannot make the extension derive a weak key from the vault password.
 * @param kdf - The parameters to check
 */
import { KDF_ALGORITHM, KDF_MAX_ITERATIONS, KDF_MIN_ITERATIONS, SALT_BYTES } from '../shared/limits.js';
import type { KdfParameters } from './kdf-parameters.interface.js';
import { VaultCryptoError } from './vault-crypto-error.js';

export function assertKdfAllowed(kdf: KdfParameters): void {
  const allowed =
    kdf.algorithm === KDF_ALGORITHM &&
    Number.isSafeInteger(kdf.iterations) &&
    kdf.iterations >= KDF_MIN_ITERATIONS &&
    kdf.iterations <= KDF_MAX_ITERATIONS &&
    kdf.salt instanceof Uint8Array &&
    kdf.salt.length === SALT_BYTES;
  if (!allowed) throw new VaultCryptoError('kdf-rejected');
}
