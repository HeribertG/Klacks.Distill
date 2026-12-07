// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The plaintext of one vault entry, format version 1 and no other: UTF-8 JSON with exactly the fields v, loginUrl, username and
 * password. Encoding refuses a login address that is not a plain HTTPS address, an empty or overlong username or password and anything
 * larger than one entry may hold; decoding refuses every other shape, so a decrypted value is either a complete entry or an error.
 * @param secret - The login address, username and password of one service
 * @param bytes - The decrypted bytes of one entry
 */
import { toServiceOrigin } from '../origin/origin-rules.js';
import { MAX_ENTRY_PLAINTEXT_BYTES, MAX_PASSWORD_LENGTH, MAX_USERNAME_LENGTH } from '../shared/limits.js';
import type { EntrySecret } from './entry-secret.interface.js';
import { VaultCryptoError } from './vault-crypto-error.js';

const ENTRY_FORMAT_VERSION = 1;
const ENTRY_FIELDS: readonly string[] = ['loginUrl', 'password', 'username', 'v'];
const UTF_8 = 'utf-8';
const encoder = new TextEncoder();

function isWithin(text: string, maxLength: number): boolean {
  return text.length > 0 && text.length <= maxLength;
}

function hasExactlyTheEntryFields(value: object): boolean {
  const fields = Object.keys(value).sort();
  return fields.length === ENTRY_FIELDS.length && fields.every((field, index) => field === ENTRY_FIELDS[index]);
}

export function encodeEntry(secret: EntrySecret): Uint8Array<ArrayBuffer> {
  const valid =
    toServiceOrigin(secret.loginUrl) !== null &&
    isWithin(secret.username, MAX_USERNAME_LENGTH) &&
    isWithin(secret.password, MAX_PASSWORD_LENGTH);
  if (!valid) throw new VaultCryptoError('entry-invalid');
  const bytes = encoder.encode(
    JSON.stringify({ v: ENTRY_FORMAT_VERSION, loginUrl: secret.loginUrl, username: secret.username, password: secret.password }),
  );
  if (bytes.length > MAX_ENTRY_PLAINTEXT_BYTES) throw new VaultCryptoError('entry-invalid');
  return bytes;
}

export function decodeEntry(bytes: Uint8Array): EntrySecret {
  let parsed: unknown;
  try {
    parsed = JSON.parse(new TextDecoder(UTF_8, { fatal: true }).decode(bytes));
  } catch {
    throw new VaultCryptoError('entry-invalid');
  }
  if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed) || !hasExactlyTheEntryFields(parsed)) {
    throw new VaultCryptoError('entry-invalid');
  }
  const { v, loginUrl, username, password } = parsed as Record<string, unknown>;
  if (v !== ENTRY_FORMAT_VERSION || typeof loginUrl !== 'string' || typeof username !== 'string' || typeof password !== 'string') {
    throw new VaultCryptoError('entry-invalid');
  }
  return { loginUrl, username, password };
}
