// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The vault's cryptography, WebCrypto only. The vault password derives a key-encryption key with PBKDF2-SHA256 (parameters checked
 * first); that key wraps a random 256-bit vault key with AES-256-GCM, with the parameters and the vault id as AAD. Entries are
 * AES-256-GCM under the vault key with a fresh 96-bit nonce each and the entry AAD. The raw vault key leaves this module only to be
 * kept in chrome.storage.session while unlocked. Every failure is a VaultCryptoError without detail.
 * @param password - The owner's vault password, never stored
 * @param vaultId - The server's vault id
 * @param rawKey - The unwrapped 32-byte vault key
 * @param iterations - PBKDF2 iterations for a new wrap (default 1,000,000; checked against the allow-list)
 */
import { entryAad, wrapAad } from './aad.js';
import type { CreatedVault } from './created-vault.interface.js';
import type { EncryptedEntry } from './encrypted-entry.interface.js';
import type { EntryContext } from './entry-context.interface.js';
import type { EntrySecret } from './entry-secret.interface.js';
import { decodeEntry, encodeEntry } from './entry-plaintext.js';
import { assertKdfAllowed } from './kdf-policy.js';
import type { KdfParameters } from './kdf-parameters.interface.js';
import { VaultCryptoError } from './vault-crypto-error.js';
import type { WrappedVaultKey } from './wrapped-vault-key.interface.js';
import { IV_BYTES, KDF_ALGORITHM, KDF_DEFAULT_ITERATIONS, SALT_BYTES, VAULT_KEY_BITS, VAULT_KEY_BYTES } from '../shared/limits.js';

const PBKDF2 = 'PBKDF2';
const SHA_256 = 'SHA-256';
const AES_GCM = 'AES-GCM';
const RAW = 'raw';
const encoder = new TextEncoder();

function randomBytes(length: number): Uint8Array<ArrayBuffer> {
  return crypto.getRandomValues(new Uint8Array(length));
}

async function deriveKek(password: string, kdf: KdfParameters): Promise<CryptoKey> {
  assertKdfAllowed(kdf);
  const material = await crypto.subtle.importKey(RAW, encoder.encode(password), PBKDF2, false, ['deriveKey']);
  return crypto.subtle.deriveKey(
    { name: PBKDF2, hash: SHA_256, salt: new Uint8Array(kdf.salt), iterations: kdf.iterations },
    material,
    { name: AES_GCM, length: VAULT_KEY_BITS },
    false,
    ['wrapKey', 'unwrapKey'],
  );
}

async function wrap(rawKey: Uint8Array, password: string, vaultId: string, iterations: number): Promise<WrappedVaultKey> {
  const kdf: KdfParameters = { algorithm: KDF_ALGORITHM, iterations, salt: randomBytes(SALT_BYTES) };
  const kek = await deriveKek(password, kdf);
  const vaultKey = await crypto.subtle.importKey(RAW, new Uint8Array(rawKey), AES_GCM, true, ['encrypt', 'decrypt']);
  const wrapIv = randomBytes(IV_BYTES);
  const wrapped = await crypto.subtle.wrapKey(RAW, vaultKey, kek, { name: AES_GCM, iv: wrapIv, additionalData: wrapAad(vaultId, kdf) });
  return { kdf, wrapIv, wrappedKey: new Uint8Array(wrapped) };
}

export async function createVault(password: string, vaultId: string, iterations: number = KDF_DEFAULT_ITERATIONS): Promise<CreatedVault> {
  const rawKey = randomBytes(VAULT_KEY_BYTES);
  return { rawKey, wrapped: await wrap(rawKey, password, vaultId, iterations) };
}

export function rewrapVault(
  rawKey: Uint8Array,
  password: string,
  vaultId: string,
  iterations: number = KDF_DEFAULT_ITERATIONS,
): Promise<WrappedVaultKey> {
  return wrap(rawKey, password, vaultId, iterations);
}

export async function unlockVault(password: string, vaultId: string, wrapped: WrappedVaultKey): Promise<Uint8Array> {
  const kek = await deriveKek(password, wrapped.kdf);
  try {
    const key = await crypto.subtle.unwrapKey(
      RAW,
      new Uint8Array(wrapped.wrappedKey),
      kek,
      { name: AES_GCM, iv: new Uint8Array(wrapped.wrapIv), additionalData: wrapAad(vaultId, wrapped.kdf) },
      AES_GCM,
      true,
      ['encrypt', 'decrypt'],
    );
    return new Uint8Array(await crypto.subtle.exportKey(RAW, key));
  } catch {
    throw new VaultCryptoError('unlock-failed');
  }
}

function entryKey(rawKey: Uint8Array, usage: KeyUsage): Promise<CryptoKey> {
  return crypto.subtle.importKey(RAW, new Uint8Array(rawKey), AES_GCM, false, [usage]);
}

export async function encryptEntry(rawKey: Uint8Array, context: EntryContext, secret: EntrySecret): Promise<EncryptedEntry> {
  const iv = randomBytes(IV_BYTES);
  const ciphertext = await crypto.subtle.encrypt(
    { name: AES_GCM, iv, additionalData: entryAad(context) },
    await entryKey(rawKey, 'encrypt'),
    encodeEntry(secret),
  );
  return { iv, ciphertext: new Uint8Array(ciphertext) };
}

export async function decryptEntry(rawKey: Uint8Array, context: EntryContext, encrypted: EncryptedEntry): Promise<EntrySecret> {
  let plaintext: ArrayBuffer;
  try {
    plaintext = await crypto.subtle.decrypt(
      { name: AES_GCM, iv: new Uint8Array(encrypted.iv), additionalData: entryAad(context) },
      await entryKey(rawKey, 'decrypt'),
      new Uint8Array(encrypted.ciphertext),
    );
  } catch {
    throw new VaultCryptoError('decrypt-failed');
  }
  return decodeEntry(new Uint8Array(plaintext));
}
