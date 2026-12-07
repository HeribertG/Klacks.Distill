// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import type { CreatedVault } from '../../src/crypto/created-vault.interface.js';
import type { EncryptedEntry } from '../../src/crypto/encrypted-entry.interface.js';
import type { EntryContext } from '../../src/crypto/entry-context.interface.js';
import type { EntrySecret } from '../../src/crypto/entry-secret.interface.js';
import { createVault, decryptEntry, encryptEntry, rewrapVault, unlockVault } from '../../src/crypto/vault-crypto.js';
import { VaultCryptoError } from '../../src/crypto/vault-crypto-error.js';
import type { WrappedVaultKey } from '../../src/crypto/wrapped-vault-key.interface.js';
import { KDF_DEFAULT_ITERATIONS, KDF_MIN_ITERATIONS } from '../../src/shared/limits.js';

const PASSWORD = 'correct horse battery staple';
const VAULT_ID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const OTHER_VAULT_ID = '7c9e6679-7425-40de-944b-e07fc1f90ae7';
const ENTRY_A = '3f2504e0-4f89-41d3-9a0c-0305e82c3301';
const ENTRY_B = '9a7b330a-a736-4a28-8f0c-6f3d1c5b2e11';
const secret: EntrySecret = {
  loginUrl: 'https://www.instagram.com/accounts/login/',
  username: 'owner@example.ch',
  password: 'S3cret!-pass',
  siteOrigins: ['https://www.instagram.com'],
};
const contextA: EntryContext = { vaultId: VAULT_ID, entryId: ENTRY_A, version: 1, serviceKey: 'instagram' };
const contextB: EntryContext = { vaultId: VAULT_ID, entryId: ENTRY_B, version: 1, serviceKey: 'discord' };

let vault: CreatedVault;
let encryptedA: EncryptedEntry;

async function failure(promise: Promise<unknown>): Promise<VaultCryptoError> {
  try {
    await promise;
  } catch (error) {
    if (error instanceof VaultCryptoError) return error;
    throw error;
  }
  throw new Error('expected a failure');
}

function flipBit(bytes: Uint8Array, index: number = 0): Uint8Array {
  const copy = new Uint8Array(bytes);
  copy[index] = (copy[index] ?? 0) ^ 1;
  return copy;
}

beforeAll(async () => {
  vault = await createVault(PASSWORD, VAULT_ID, KDF_MIN_ITERATIONS);
  encryptedA = await encryptEntry(vault.rawKey, contextA, secret);
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe('vault cryptography', () => {
  it('1. creates a vault with the default cost, a fresh salt and nonce and a 48-byte wrapped key', async () => {
    const started = performance.now();
    const created = await createVault(PASSWORD, VAULT_ID);
    const elapsedMs = Math.round(performance.now() - started);
    process.stdout.write(`createVault with ${KDF_DEFAULT_ITERATIONS} iterations took ${elapsedMs} ms in Node\n`);
    expect(created.wrapped.kdf.algorithm).toBe('PBKDF2-SHA256');
    expect(created.wrapped.kdf.iterations).toBe(1_000_000);
    expect(created.wrapped.kdf.salt.length).toBe(16);
    expect(created.wrapped.wrapIv.length).toBe(12);
    expect(created.wrapped.wrappedKey.length).toBe(48);
    expect(created.rawKey.length).toBe(32);
    expect([...created.wrapped.kdf.salt]).not.toEqual([...vault.wrapped.kdf.salt]);
    expect([...created.wrapped.wrapIv]).not.toEqual([...vault.wrapped.wrapIv]);
    expect([...created.rawKey]).not.toEqual([...vault.rawKey]);
  });

  it('2. round-trips the vault key and an entry', async () => {
    const rawKey = await unlockVault(PASSWORD, VAULT_ID, vault.wrapped);
    expect([...rawKey]).toEqual([...vault.rawKey]);
    expect(await decryptEntry(rawKey, contextA, encryptedA)).toEqual(secret);
    expect(encryptedA.iv.length).toBe(12);
  });

  it('3. fails to unlock with a wrong password', async () => {
    expect((await failure(unlockVault(`${PASSWORD}!`, VAULT_ID, vault.wrapped))).code).toBe('unlock-failed');
    expect((await failure(unlockVault('', VAULT_ID, vault.wrapped))).code).toBe('unlock-failed');
  });

  it('4. refuses weak or foreign derivation parameters before any WebCrypto call', async () => {
    const importKey = vi.spyOn(crypto.subtle, 'importKey');
    const deriveKey = vi.spyOn(crypto.subtle, 'deriveKey');
    const deriveBits = vi.spyOn(crypto.subtle, 'deriveBits');
    const weak: WrappedVaultKey[] = [
      { ...vault.wrapped, kdf: { ...vault.wrapped.kdf, iterations: 599_999 } },
      { ...vault.wrapped, kdf: { ...vault.wrapped.kdf, iterations: 1 } },
      { ...vault.wrapped, kdf: { ...vault.wrapped.kdf, salt: new Uint8Array(15) } },
      { ...vault.wrapped, kdf: { ...vault.wrapped.kdf, algorithm: 'PBKDF2-SHA1' } },
    ];
    for (const wrapped of weak) {
      expect((await failure(unlockVault(PASSWORD, VAULT_ID, wrapped))).code).toBe('kdf-rejected');
    }
    expect((await failure(createVault(PASSWORD, VAULT_ID, 599_999))).code).toBe('kdf-rejected');
    expect((await failure(rewrapVault(vault.rawKey, PASSWORD, VAULT_ID, 599_999))).code).toBe('kdf-rejected');
    expect(importKey).not.toHaveBeenCalled();
    expect(deriveKey).not.toHaveBeenCalled();
    expect(deriveBits).not.toHaveBeenCalled();
  });

  it('5. binds the wrapped key to the vault id and to every derivation parameter', async () => {
    const otherIterations = { ...vault.wrapped, kdf: { ...vault.wrapped.kdf, iterations: 600_001 } };
    const otherSalt = { ...vault.wrapped, kdf: { ...vault.wrapped.kdf, salt: flipBit(vault.wrapped.kdf.salt) } };
    expect((await failure(unlockVault(PASSWORD, VAULT_ID, otherIterations))).code).toBe('unlock-failed');
    expect((await failure(unlockVault(PASSWORD, VAULT_ID, otherSalt))).code).toBe('unlock-failed');
    expect((await failure(unlockVault(PASSWORD, OTHER_VAULT_ID, vault.wrapped))).code).toBe('unlock-failed');
  });

  it('6. fails to decrypt an entry under any other id, version, service key or vault', async () => {
    const others: EntryContext[] = [
      { ...contextA, entryId: ENTRY_B },
      { ...contextA, version: 2 },
      { ...contextA, serviceKey: 'discord' },
      { ...contextA, vaultId: OTHER_VAULT_ID },
      contextB,
    ];
    for (const context of others) {
      expect((await failure(decryptEntry(vault.rawKey, context, encryptedA))).code).toBe('decrypt-failed');
    }
    const encryptedB = await encryptEntry(vault.rawKey, contextB, { ...secret, loginUrl: 'https://discord.com/login', siteOrigins: ['https://discord.com'] });
    expect((await failure(decryptEntry(vault.rawKey, contextA, encryptedB))).code).toBe('decrypt-failed');
    expect((await decryptEntry(vault.rawKey, contextB, encryptedB)).loginUrl).toBe('https://discord.com/login');
  });

  it('7. never repeats a nonce or a ciphertext for the same secret', async () => {
    const again = await encryptEntry(vault.rawKey, contextA, secret);
    expect([...again.iv]).not.toEqual([...encryptedA.iv]);
    expect([...again.ciphertext]).not.toEqual([...encryptedA.ciphertext]);
    expect(await decryptEntry(vault.rawKey, contextA, again)).toEqual(secret);
  });

  it('8. re-wraps the same vault key under a new password', async () => {
    const newPassword = 'a completely new vault password';
    const rewrapped = await rewrapVault(vault.rawKey, newPassword, VAULT_ID, KDF_MIN_ITERATIONS);
    expect([...(await unlockVault(newPassword, VAULT_ID, rewrapped))]).toEqual([...vault.rawKey]);
    expect((await failure(unlockVault(PASSWORD, VAULT_ID, rewrapped))).code).toBe('unlock-failed');
    expect([...rewrapped.kdf.salt]).not.toEqual([...vault.wrapped.kdf.salt]);
  });

  it('9. gives no output for a flipped bit in ciphertext, nonce or wrapped key', async () => {
    const lastIndex = encryptedA.ciphertext.length - 1;
    expect((await failure(decryptEntry(vault.rawKey, contextA, { ...encryptedA, ciphertext: flipBit(encryptedA.ciphertext) }))).code).toBe('decrypt-failed');
    expect((await failure(decryptEntry(vault.rawKey, contextA, { ...encryptedA, ciphertext: flipBit(encryptedA.ciphertext, lastIndex) }))).code).toBe('decrypt-failed');
    expect((await failure(decryptEntry(vault.rawKey, contextA, { ...encryptedA, iv: flipBit(encryptedA.iv) }))).code).toBe('decrypt-failed');
    expect((await failure(decryptEntry(flipBit(vault.rawKey), contextA, encryptedA))).code).toBe('decrypt-failed');
    expect((await failure(unlockVault(PASSWORD, VAULT_ID, { ...vault.wrapped, wrappedKey: flipBit(vault.wrapped.wrappedKey) }))).code).toBe('unlock-failed');
    expect((await failure(unlockVault(PASSWORD, VAULT_ID, { ...vault.wrapped, wrapIv: flipBit(vault.wrapped.wrapIv) }))).code).toBe('unlock-failed');
  });

  it('10. reports every failure with its code as the only message', async () => {
    const failures = [
      await failure(unlockVault(`${PASSWORD}!`, VAULT_ID, vault.wrapped)),
      await failure(decryptEntry(vault.rawKey, contextB, encryptedA)),
      await failure(createVault(PASSWORD, VAULT_ID, 1)),
      await failure(encryptEntry(vault.rawKey, contextA, { ...secret, loginUrl: 'http://www.instagram.com/' })),
      await failure(encryptEntry(vault.rawKey, { ...contextA, serviceKey: 'a|b' }, secret)),
    ];
    expect(failures.map((error) => error.code)).toEqual(['unlock-failed', 'decrypt-failed', 'kdf-rejected', 'entry-invalid', 'aad-invalid']);
    for (const error of failures) {
      expect(error.message).toBe(error.code);
      expect(error.name).toBe('VaultCryptoError');
      expect(JSON.stringify(error)).not.toContain(PASSWORD);
      expect(String(error.stack)).not.toContain(secret.password);
    }
  });

  it('refuses a ciphertext that decrypts to something other than an entry', async () => {
    const key = await crypto.subtle.importKey('raw', new Uint8Array(vault.rawKey), 'AES-GCM', false, ['encrypt']);
    const iv = crypto.getRandomValues(new Uint8Array(12));
    const aad = new TextEncoder().encode(`distill-vault/v1|entry|${VAULT_ID}|${ENTRY_A}|1|instagram`);
    const ciphertext = await crypto.subtle.encrypt({ name: 'AES-GCM', iv, additionalData: aad }, key, new TextEncoder().encode('{"v":2}'));
    const forged = { iv, ciphertext: new Uint8Array(ciphertext) };
    expect((await failure(decryptEntry(vault.rawKey, contextA, forged))).code).toBe('entry-invalid');
  });
});
