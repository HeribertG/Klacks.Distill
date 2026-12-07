// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { entryAad, wrapAad } from '../../src/crypto/aad.js';
import type { EntryContext } from '../../src/crypto/entry-context.interface.js';
import type { KdfParameters } from '../../src/crypto/kdf-parameters.interface.js';
import { VaultCryptoError } from '../../src/crypto/vault-crypto-error.js';

const decoder = new TextDecoder();
const kdf: KdfParameters = { algorithm: 'PBKDF2-SHA256', iterations: 600_000, salt: new Uint8Array(16) };
const context: EntryContext = { vaultId: 'v', entryId: 'e', version: 1, serviceKey: 'instagram' };

function codeOf(action: () => unknown): string | undefined {
  try {
    action();
  } catch (error) {
    return error instanceof VaultCryptoError ? error.code : undefined;
  }
  return undefined;
}

describe('aad', () => {
  it('builds the wrap AAD from the vault id and every key-derivation parameter', () => {
    expect(decoder.decode(wrapAad('v', kdf))).toBe('distill-vault/v1|wrap|v|PBKDF2-SHA256|600000|AAAAAAAAAAAAAAAAAAAAAA==');
  });

  it('builds the entry AAD from the vault id, entry id, version and service key', () => {
    expect(decoder.decode(entryAad(context))).toBe('distill-vault/v1|entry|v|e|1|instagram');
  });

  it('changes with every single field', () => {
    const base = decoder.decode(entryAad(context));
    expect(decoder.decode(entryAad({ ...context, vaultId: 'w' }))).not.toBe(base);
    expect(decoder.decode(entryAad({ ...context, entryId: 'f' }))).not.toBe(base);
    expect(decoder.decode(entryAad({ ...context, version: 2 }))).not.toBe(base);
    expect(decoder.decode(entryAad({ ...context, serviceKey: 'discord' }))).not.toBe(base);
    const wrapBase = decoder.decode(wrapAad('v', kdf));
    expect(decoder.decode(wrapAad('w', kdf))).not.toBe(wrapBase);
    expect(decoder.decode(wrapAad('v', { ...kdf, iterations: 600_001 }))).not.toBe(wrapBase);
    expect(decoder.decode(wrapAad('v', { ...kdf, salt: new Uint8Array(16).fill(1) }))).not.toBe(wrapBase);
  });

  it('refuses an empty field or one that contains the separator', () => {
    expect(codeOf(() => entryAad({ ...context, vaultId: '' }))).toBe('aad-invalid');
    expect(codeOf(() => entryAad({ ...context, entryId: 'a|b' }))).toBe('aad-invalid');
    expect(codeOf(() => entryAad({ ...context, serviceKey: '' }))).toBe('aad-invalid');
    expect(codeOf(() => entryAad({ ...context, serviceKey: 'instagram|1' }))).toBe('aad-invalid');
    expect(codeOf(() => wrapAad('', kdf))).toBe('aad-invalid');
    expect(codeOf(() => wrapAad('v|w', kdf))).toBe('aad-invalid');
    expect(codeOf(() => wrapAad('v', { ...kdf, algorithm: 'PBKDF2|SHA256' }))).toBe('aad-invalid');
  });
});
