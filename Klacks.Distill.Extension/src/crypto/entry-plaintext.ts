// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The plaintext of one vault entry, format version 1 and no other: UTF-8 JSON with exactly the fields v, loginUrl, username, password
 * and siteOrigins. The site origins are the exact HTTPS origins of the service a link from Distill may open with this entry; the origin
 * of the login address is always one of them. Encoding and decoding apply the same rules: a login address that is not a plain HTTPS
 * address, an empty or overlong username or password, a site that is not a canonical origin, a set without the login origin, a
 * repeated site, too many sites or anything larger than one entry may hold is refused, so a decrypted value is either a complete,
 * valid entry or an error.
 * @param secret - The login address, username, password and site origins of one service
 * @param bytes - The decrypted bytes of one entry
 */
import { toServiceOrigin } from '../origin/origin-rules.js';
import { MAX_ENTRY_PLAINTEXT_BYTES, MAX_PASSWORD_LENGTH, MAX_SITE_ORIGINS, MAX_USERNAME_LENGTH } from '../shared/limits.js';
import type { EntrySecret } from './entry-secret.interface.js';
import { VaultCryptoError } from './vault-crypto-error.js';

const ENTRY_FORMAT_VERSION = 1;
const ENTRY_FIELDS: readonly string[] = ['loginUrl', 'password', 'siteOrigins', 'username', 'v'];
const UTF_8 = 'utf-8';
const encoder = new TextEncoder();

function isWithin(text: string, maxLength: number): boolean {
  return text.length > 0 && text.length <= maxLength;
}

function hasExactlyTheEntryFields(value: object): boolean {
  const fields = Object.keys(value).sort();
  return fields.length === ENTRY_FIELDS.length && fields.every((field, index) => field === ENTRY_FIELDS[index]);
}

function isValidSiteSet(siteOrigins: unknown, loginOrigin: string): siteOrigins is string[] {
  return (
    Array.isArray(siteOrigins) &&
    siteOrigins.length <= MAX_SITE_ORIGINS &&
    siteOrigins.every((origin: unknown) => typeof origin === 'string' && toServiceOrigin(origin) === origin) &&
    new Set(siteOrigins).size === siteOrigins.length &&
    siteOrigins.includes(loginOrigin)
  );
}

function isValidEntry(loginUrl: string, username: string, password: string, siteOrigins: unknown): siteOrigins is string[] {
  const loginOrigin = toServiceOrigin(loginUrl);
  return (
    loginOrigin !== null &&
    isWithin(username, MAX_USERNAME_LENGTH) &&
    isWithin(password, MAX_PASSWORD_LENGTH) &&
    isValidSiteSet(siteOrigins, loginOrigin)
  );
}

export function encodeEntry(secret: EntrySecret): Uint8Array<ArrayBuffer> {
  if (!isValidEntry(secret.loginUrl, secret.username, secret.password, secret.siteOrigins)) throw new VaultCryptoError('entry-invalid');
  const { loginUrl, username, password, siteOrigins } = secret;
  const bytes = encoder.encode(JSON.stringify({ v: ENTRY_FORMAT_VERSION, loginUrl, username, password, siteOrigins }));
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
  const { v, loginUrl, username, password, siteOrigins } = parsed as Record<string, unknown>;
  if (v !== ENTRY_FORMAT_VERSION || typeof loginUrl !== 'string' || typeof username !== 'string' || typeof password !== 'string') {
    throw new VaultCryptoError('entry-invalid');
  }
  if (!isValidEntry(loginUrl, username, password, siteOrigins)) throw new VaultCryptoError('entry-invalid');
  return { loginUrl, username, password, siteOrigins };
}
