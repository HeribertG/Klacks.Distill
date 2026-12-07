// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { decodeEntry, encodeEntry } from '../../src/crypto/entry-plaintext.js';
import type { EntrySecret } from '../../src/crypto/entry-secret.interface.js';
import { VaultCryptoError } from '../../src/crypto/vault-crypto-error.js';
import { MAX_ENTRY_PLAINTEXT_BYTES, MAX_PASSWORD_LENGTH, MAX_USERNAME_LENGTH } from '../../src/shared/limits.js';

const encoder = new TextEncoder();
const secret: EntrySecret = { loginUrl: 'https://www.instagram.com/accounts/login/', username: 'käthe@example.ch', password: 'pä$$wort "1"' };

function codeOf(action: () => unknown): string | undefined {
  try {
    action();
  } catch (error) {
    return error instanceof VaultCryptoError ? error.code : 'other';
  }
  return undefined;
}

function bytesOf(value: unknown): Uint8Array {
  return encoder.encode(JSON.stringify(value));
}

describe('entry plaintext', () => {
  it('round-trips an entry as versioned JSON', () => {
    const bytes = encodeEntry(secret);
    expect(JSON.parse(new TextDecoder().decode(bytes))).toEqual({ v: 1, ...secret });
    expect(decodeEntry(bytes)).toEqual(secret);
  });

  it('accepts the longest username and password', () => {
    const longest = { ...secret, username: 'u'.repeat(MAX_USERNAME_LENGTH), password: 'p'.repeat(MAX_PASSWORD_LENGTH) };
    expect(decodeEntry(encodeEntry(longest))).toEqual(longest);
  });

  it.each([
    ['a plain http address', { ...secret, loginUrl: 'http://www.instagram.com/' }],
    ['a script address', { ...secret, loginUrl: 'javascript:alert(1)' }],
    ['an address with credentials', { ...secret, loginUrl: 'https://user:pw@www.instagram.com/' }],
    ['no address', { ...secret, loginUrl: '' }],
    ['an empty username', { ...secret, username: '' }],
    ['an empty password', { ...secret, password: '' }],
    ['a username that is too long', { ...secret, username: 'u'.repeat(MAX_USERNAME_LENGTH + 1) }],
    ['a password that is too long', { ...secret, password: 'p'.repeat(MAX_PASSWORD_LENGTH + 1) }],
    ['more bytes than one entry may hold', { ...secret, loginUrl: `https://www.instagram.com/${'x'.repeat(MAX_ENTRY_PLAINTEXT_BYTES)}` }],
  ])('refuses to encode %s', (_name, invalid) => {
    expect(codeOf(() => encodeEntry(invalid))).toBe('entry-invalid');
  });

  it('refuses text that passes the character limits but not the byte limit', () => {
    const wide = { ...secret, username: '€'.repeat(MAX_USERNAME_LENGTH), password: '\u0001'.repeat(MAX_PASSWORD_LENGTH) };
    expect(encoder.encode(JSON.stringify(wide)).length).toBeGreaterThan(MAX_ENTRY_PLAINTEXT_BYTES);
    expect(codeOf(() => encodeEntry(wide))).toBe('entry-invalid');
  });

  it.each([
    ['another format version', bytesOf({ v: 2, ...secret })],
    ['a version given as text', bytesOf({ v: '1', ...secret })],
    ['a missing field', bytesOf({ v: 1, loginUrl: secret.loginUrl, username: secret.username })],
    ['a field that is not text', bytesOf({ v: 1, ...secret, password: 5 })],
    ['an extra field', bytesOf({ v: 1, ...secret, totp: 'x' })],
    ['an array', bytesOf([1, 2])],
    ['null', bytesOf(null)],
    ['text that is not JSON', encoder.encode('{not json')],
    ['bytes that are not UTF-8', new Uint8Array([0xff, 0xfe, 0xfd])],
    ['nothing', new Uint8Array(0)],
  ])('refuses to decode %s', (_name, bytes) => {
    expect(codeOf(() => decodeEntry(bytes))).toBe('entry-invalid');
  });
});
