// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The client of Distill's device routes, the only server routes the extension calls. Every request leaves without cookies, follows no
 * redirect, bypasses the cache and carries the request-guard header; device calls add the bearer token, pairing never does. Every
 * request, including the reading of its answer, is aborted after a fixed time and then counts as a network failure. Answers are
 * untrusted: ids must be GUIDs, byte fields must be Base64, entries with an unknown service key are dropped, and every failure becomes a
 * VaultApiError that holds a fixed code and at most the server's one-word refusal. Byte lengths are fixed in both directions: salt,
 * nonces and wrapped key have exactly one length and an entry's ciphertext a range. A vault whose key fields have another length is a
 * server failure; a stored entry with another length keeps its id and loses its content, so it can still be listed, replaced and
 * deleted; nothing with another length is ever sent.
 * @param distillOrigin - The paired Distill origin (scheme, host and port)
 * @param token - The device token, or null before pairing
 * @param fetchFn - The fetch function (injected for tests)
 */
import { fromBase64, toBase64 } from '../crypto/base64.js';
import type { EncryptedEntry } from '../crypto/encrypted-entry.interface.js';
import type { WrappedVaultKey } from '../crypto/wrapped-vault-key.interface.js';
import { DEVICE_TOKEN_PREFIX } from '../shared/device-token.js';
import { isGuid } from '../shared/guid.js';
import {
  API_TIMEOUT_MS,
  IV_BYTES,
  MAX_ENTRY_CIPHERTEXT_BYTES,
  MIN_ENTRY_CIPHERTEXT_BYTES,
  SALT_BYTES,
  WRAPPED_KEY_BYTES,
} from '../shared/limits.js';
import { VAULT_SERVICE_KEYS } from '../shared/vault-service-keys.js';
import type { DeviceVaultEntry } from './device-vault-entry.interface.js';
import type { DeviceVaultView } from './device-vault-view.interface.js';
import type { PairingResult } from './pairing-result.interface.js';
import type { VaultApiErrorCode } from './vault-api-error-code.type.js';
import { VaultApiError } from './vault-api-error.js';
import type { VaultApiPort } from './vault-api-port.interface.js';

const DEVICE_BASE = '/api/vault/device';
const PAIR_PATH = `${DEVICE_BASE}/pair`;
const VAULT_PATH = `${DEVICE_BASE}/vault`;
const KEY_PATH = `${DEVICE_BASE}/vault/key`;
const ENTRIES_PATH = `${DEVICE_BASE}/entries`;
const GUARD_HEADER = 'X-Distill-Request';
const GUARD_VALUE = '1';
const AUTHORIZATION_HEADER = 'Authorization';
const BEARER_PREFIX = 'Bearer ';
const CONTENT_TYPE_HEADER = 'Content-Type';
const JSON_MEDIA_TYPE = 'application/json';
const REFUSAL_PATTERN = /^[A-Za-z]{1,64}$/;
const STATUS_NO_CONTENT = 204;
const STATUS_CODES: Readonly<Record<number, VaultApiErrorCode>> = {
  400: 'invalid',
  401: 'unauthorized',
  403: 'forbidden',
  404: 'not-found',
  409: 'conflict',
  413: 'too-large',
};

function asRecord(value: unknown): Record<string, unknown> {
  if (typeof value !== 'object' || value === null || Array.isArray(value)) throw new VaultApiError('server');
  return value as Record<string, unknown>;
}

function asCount(value: unknown): number {
  if (typeof value !== 'number' || !Number.isSafeInteger(value) || value < 0) throw new VaultApiError('server');
  return value;
}

function asBytes(value: unknown): Uint8Array {
  if (typeof value !== 'string') throw new VaultApiError('server');
  try {
    return fromBase64(value);
  } catch {
    throw new VaultApiError('server');
  }
}

function hasEntryLengths(encrypted: EncryptedEntry): boolean {
  const { iv, ciphertext } = encrypted;
  return iv.length === IV_BYTES && ciphertext.length >= MIN_ENTRY_CIPHERTEXT_BYTES && ciphertext.length <= MAX_ENTRY_CIPHERTEXT_BYTES;
}

function hasKeyLengths(wrapped: WrappedVaultKey): boolean {
  return wrapped.kdf.salt.length === SALT_BYTES && wrapped.wrapIv.length === IV_BYTES && wrapped.wrappedKey.length === WRAPPED_KEY_BYTES;
}

function asGuid(value: unknown): string {
  if (!isGuid(value)) throw new VaultApiError('server');
  return value;
}

function toEntry(value: unknown): DeviceVaultEntry | null {
  const wire = asRecord(value);
  const id = asGuid(wire['id']);
  const version = asCount(wire['version']);
  const serviceKey = wire['serviceKey'];
  if (typeof serviceKey !== 'string' || !VAULT_SERVICE_KEYS.includes(serviceKey)) return null;
  const encrypted: EncryptedEntry | null = version === 0 ? null : { iv: asBytes(wire['iv']), ciphertext: asBytes(wire['ciphertext']) };
  return { id, serviceKey, version, encrypted: encrypted !== null && hasEntryLengths(encrypted) ? encrypted : null };
}

function toWrapped(wire: Record<string, unknown>): WrappedVaultKey {
  const algorithm = wire['kdfAlgorithm'];
  const iterations = wire['kdfIterations'];
  if (typeof algorithm !== 'string' || typeof iterations !== 'number') throw new VaultApiError('server');
  const wrapped: WrappedVaultKey = {
    kdf: { algorithm, iterations, salt: asBytes(wire['kdfSalt']) },
    wrapIv: asBytes(wire['wrapIv']),
    wrappedKey: asBytes(wire['wrappedKey']),
  };
  if (!hasKeyLengths(wrapped)) throw new VaultApiError('server');
  return wrapped;
}

async function refusalOf(response: Response): Promise<string | null> {
  try {
    const result: unknown = asRecord(await response.json())['result'];
    return typeof result === 'string' && REFUSAL_PATTERN.test(result) ? result : null;
  } catch {
    return null;
  }
}

export class VaultApi implements VaultApiPort {
  constructor(
    private readonly distillOrigin: string,
    private readonly token: string | null,
    private readonly fetchFn: typeof fetch = fetch.bind(globalThis),
  ) {}

  async pair(code: string, deviceName: string): Promise<PairingResult> {
    const wire = asRecord(await this.request('POST', PAIR_PATH, { code, deviceName }, false));
    const token = wire['plainKey'];
    if (typeof token !== 'string' || !token.startsWith(DEVICE_TOKEN_PREFIX)) throw new VaultApiError('server');
    return { deviceId: asGuid(wire['deviceId']), token };
  }

  async getVault(): Promise<DeviceVaultView> {
    const wire = asRecord(await this.request('GET', VAULT_PATH));
    const entries = wire['entries'];
    if (typeof wire['initialized'] !== 'boolean' || !Array.isArray(entries)) throw new VaultApiError('server');
    return {
      vaultId: asGuid(wire['vaultId']),
      initialized: wire['initialized'],
      keyVersion: asCount(wire['keyVersion']),
      wrapped: wire['initialized'] ? toWrapped(wire) : null,
      entries: entries.map(toEntry).filter((entry): entry is DeviceVaultEntry => entry !== null),
    };
  }

  async setKey(expectedKeyVersion: number, wrapped: WrappedVaultKey): Promise<void> {
    if (!hasKeyLengths(wrapped)) throw new VaultApiError('invalid');
    await this.request('PUT', KEY_PATH, {
      expectedKeyVersion,
      kdf: { algorithm: wrapped.kdf.algorithm, iterations: wrapped.kdf.iterations, salt: toBase64(wrapped.kdf.salt) },
      wrapIv: toBase64(wrapped.wrapIv),
      wrappedKey: toBase64(wrapped.wrappedKey),
    });
  }

  async reserveEntry(serviceKey: string): Promise<string> {
    return asGuid(asRecord(await this.request('POST', ENTRIES_PATH, { serviceKey }))['entryId']);
  }

  async storeEntry(id: string, version: number, encrypted: EncryptedEntry): Promise<void> {
    if (!hasEntryLengths(encrypted)) throw new VaultApiError('invalid');
    await this.request('PUT', this.entryPath(id), { version, iv: toBase64(encrypted.iv), ciphertext: toBase64(encrypted.ciphertext) });
  }

  async deleteEntry(id: string): Promise<void> {
    await this.request('DELETE', this.entryPath(id));
  }

  private entryPath(id: string): string {
    if (!isGuid(id)) throw new VaultApiError('invalid');
    return `${ENTRIES_PATH}/${id}`;
  }

  private async request(method: string, path: string, body?: unknown, withToken: boolean = true): Promise<unknown> {
    const headers: Record<string, string> = { [GUARD_HEADER]: GUARD_VALUE };
    if (withToken) {
      if (this.token === null) throw new VaultApiError('unauthorized');
      headers[AUTHORIZATION_HEADER] = `${BEARER_PREFIX}${this.token}`;
    }
    const timeLimit = new AbortController();
    const init: RequestInit = { method, headers, credentials: 'omit', redirect: 'error', cache: 'no-store', signal: timeLimit.signal };
    if (body !== undefined) {
      headers[CONTENT_TYPE_HEADER] = JSON_MEDIA_TYPE;
      init.body = JSON.stringify(body);
    }
    const timer = setTimeout(() => timeLimit.abort(), API_TIMEOUT_MS);
    try {
      return await this.exchange(`${this.distillOrigin}${path}`, init);
    } catch (error) {
      throw timeLimit.signal.aborted ? new VaultApiError('network') : error;
    } finally {
      clearTimeout(timer);
    }
  }

  private async exchange(url: string, init: RequestInit): Promise<unknown> {
    let response: Response;
    try {
      response = await this.fetchFn(url, init);
    } catch {
      throw new VaultApiError('network');
    }
    if (!response.ok) throw new VaultApiError(STATUS_CODES[response.status] ?? 'server', await refusalOf(response));
    if (response.status === STATUS_NO_CONTENT) return null;
    try {
      return await response.json();
    } catch {
      throw new VaultApiError('server');
    }
  }
}
