// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the additional authenticated data of the two AES-GCM uses, versioned and in fixed field order: the wrap of the vault key binds
 * the vault id and every key-derivation parameter; an entry binds the vault id, its entry id, its version and its service key, so a
 * server that swaps, replays across entries or relabels a ciphertext makes decryption fail.
 * @param vaultId - The server's vault id
 * @param kdf - The key-derivation parameters stored next to the wrapped key
 * @param context - The entry's ids, version and service key
 */
import { toBase64 } from './base64.js';
import type { EntryContext } from './entry-context.interface.js';
import type { KdfParameters } from './kdf-parameters.interface.js';
import { VaultCryptoError } from './vault-crypto-error.js';

const AAD_PREFIX = 'distill-vault/v1';
const AAD_SEPARATOR = '|';
const WRAP_PURPOSE = 'wrap';
const ENTRY_PURPOSE = 'entry';
const encoder = new TextEncoder();

function join(fields: readonly string[]): Uint8Array<ArrayBuffer> {
  if (fields.some((field) => field.length === 0 || field.includes(AAD_SEPARATOR))) throw new VaultCryptoError('aad-invalid');
  return encoder.encode([AAD_PREFIX, ...fields].join(AAD_SEPARATOR));
}

export function wrapAad(vaultId: string, kdf: KdfParameters): Uint8Array<ArrayBuffer> {
  return join([WRAP_PURPOSE, vaultId, kdf.algorithm, String(kdf.iterations), toBase64(kdf.salt)]);
}

export function entryAad(context: EntryContext): Uint8Array<ArrayBuffer> {
  return join([ENTRY_PURPOSE, context.vaultId, context.entryId, String(context.version), context.serviceKey]);
}
