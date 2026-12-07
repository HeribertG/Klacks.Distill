// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, describe, expect, it, vi } from 'vitest';
import { VaultApi } from '../../src/api/vault-api.js';
import { VaultApiError } from '../../src/api/vault-api-error.js';
import { toBase64 } from '../../src/crypto/base64.js';
import { API_TIMEOUT_MS } from '../../src/shared/limits.js';

const ORIGIN = 'https://distill.example.ch';
const TOKEN = 'distill_vault_0123456789abcdef';
const VAULT_ID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const ENTRY_ID = '3f2504e0-4f89-41d3-9a0c-0305e82c3301';
const OTHER_ENTRY_ID = '9a7b330a-a736-4a28-8f0c-6f3d1c5b2e11';
const DEVICE_ID = '7c9e6679-7425-40de-944b-e07fc1f90ae7';
const salt = new Uint8Array(16).fill(1);
const wrapIv = new Uint8Array(12).fill(2);
const wrappedKey = new Uint8Array(48).fill(3);
const iv = new Uint8Array(12).fill(4);
const ciphertext = new Uint8Array(64).fill(5);

interface Call {
  url: string;
  init: RequestInit;
}

function fakeFetch(status: number, body?: unknown): { calls: Call[]; fetchFn: typeof fetch } {
  const calls: Call[] = [];
  const fetchFn = (async (url: string, init: RequestInit) => {
    calls.push({ url, init });
    return new Response(body === undefined ? null : typeof body === 'string' ? body : JSON.stringify(body), { status });
  }) as typeof fetch;
  return { calls, fetchFn };
}

function headersOf(call: Call | undefined): Record<string, string> {
  return (call?.init.headers ?? {}) as Record<string, string>;
}

async function failure(promise: Promise<unknown>): Promise<VaultApiError> {
  try {
    await promise;
  } catch (error) {
    if (error instanceof VaultApiError) return error;
    throw error;
  }
  throw new Error('expected a failure');
}

const initializedVault = {
  vaultId: VAULT_ID,
  initialized: true,
  keyVersion: 2,
  kdfAlgorithm: 'PBKDF2-SHA256',
  kdfIterations: 1_000_000,
  kdfSalt: toBase64(salt),
  wrapIv: toBase64(wrapIv),
  wrappedKey: toBase64(wrappedKey),
  entries: [
    { id: ENTRY_ID, serviceKey: 'instagram', version: 3, iv: toBase64(iv), ciphertext: toBase64(ciphertext), updatedUtc: '2026-12-07T10:00:00Z' },
    { id: OTHER_ENTRY_ID, serviceKey: 'discord', version: 0, iv: null, ciphertext: null, updatedUtc: '2026-12-07T10:00:00Z' },
  ],
};

describe('vault api: every request', () => {
  it('sends no cookie, follows no redirect, uses no cache and carries the guard header and the bearer token', async () => {
    const { calls, fetchFn } = fakeFetch(200, initializedVault);
    await new VaultApi(ORIGIN, TOKEN, fetchFn).getVault();
    const [call] = calls;
    expect(call?.url).toBe(`${ORIGIN}/api/vault/device/vault`);
    expect(call?.init.method).toBe('GET');
    expect(call?.init.credentials).toBe('omit');
    expect(call?.init.redirect).toBe('error');
    expect(call?.init.cache).toBe('no-store');
    expect(headersOf(call)).toEqual({ 'X-Distill-Request': '1', Authorization: `Bearer ${TOKEN}` });
    expect(call?.init.body).toBeUndefined();
  });

  it('sets no referrer policy, because no-referrer would turn the Origin header of a write into null', async () => {
    const { calls, fetchFn } = fakeFetch(204);
    await new VaultApi(ORIGIN, TOKEN, fetchFn).deleteEntry(ENTRY_ID);
    expect(Object.keys(calls[0]?.init ?? {}).sort()).toEqual(['cache', 'credentials', 'headers', 'method', 'redirect', 'signal']);
  });

  it('pairs without any token, even when one is known', async () => {
    const { calls, fetchFn } = fakeFetch(201, { deviceId: DEVICE_ID, plainKey: TOKEN });
    const result = await new VaultApi(ORIGIN, TOKEN, fetchFn).pair('ABCD-EFGH', 'Chrome');
    expect(result).toEqual({ deviceId: DEVICE_ID, token: TOKEN });
    const [call] = calls;
    expect(call?.url).toBe(`${ORIGIN}/api/vault/device/pair`);
    expect(call?.init.method).toBe('POST');
    expect(headersOf(call)).toEqual({ 'X-Distill-Request': '1', 'Content-Type': 'application/json' });
    expect(JSON.parse(String(call?.init.body))).toEqual({ code: 'ABCD-EFGH', deviceName: 'Chrome' });
    expect(call?.init.credentials).toBe('omit');
  });

  it('refuses a device call without a token before any request', async () => {
    const { calls, fetchFn } = fakeFetch(200, initializedVault);
    expect((await failure(new VaultApi(ORIGIN, null, fetchFn).getVault())).code).toBe('unauthorized');
    expect(calls.length).toBe(0);
  });
});

describe('vault api: time limit', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  function untilAborted(init: RequestInit): Promise<never> {
    return new Promise((_resolve, reject) => {
      init.signal?.addEventListener('abort', () => reject(new DOMException('The operation was aborted.', 'AbortError')));
    });
  }

  it('gives up on a request that never answers after the time limit, as a network failure', async () => {
    vi.useFakeTimers();
    const fetchFn = ((_url: string, init: RequestInit) => untilAborted(init)) as typeof fetch;
    let outcome = 'pending';
    const call = failure(new VaultApi(ORIGIN, TOKEN, fetchFn).getVault()).then((error) => (outcome = error.code));
    await vi.advanceTimersByTimeAsync(API_TIMEOUT_MS - 1);
    expect(outcome).toBe('pending');
    await vi.advanceTimersByTimeAsync(1);
    await call;
    expect(outcome).toBe('network');
  });

  it('gives up on an answer whose body never ends, too', async () => {
    vi.useFakeTimers();
    const fetchFn = (async (_url: string, init: RequestInit) => ({ ok: true, status: 200, json: () => untilAborted(init) })) as unknown as typeof fetch;
    let outcome = 'pending';
    const call = failure(new VaultApi(ORIGIN, TOKEN, fetchFn).getVault()).then((error) => (outcome = error.code));
    await vi.advanceTimersByTimeAsync(API_TIMEOUT_MS - 1);
    expect(outcome).toBe('pending');
    await vi.advanceTimersByTimeAsync(1);
    await call;
    expect(outcome).toBe('network');
  });

  it.each([
    ['an answer', 200, initializedVault],
    ['an empty answer', 204, undefined],
    ['a refusal', 409, { result: 'VersionConflict' }],
  ])('leaves no timer behind after %s', async (_name, status, body) => {
    vi.useFakeTimers();
    const { fetchFn } = fakeFetch(status, body);
    await new VaultApi(ORIGIN, TOKEN, fetchFn).getVault().catch(() => undefined);
    expect(vi.getTimerCount()).toBe(0);
  });

  it('gives every device call and the pairing its own time limit', async () => {
    const { calls, fetchFn } = fakeFetch(204);
    const api = new VaultApi(ORIGIN, TOKEN, fetchFn);
    await api.deleteEntry(ENTRY_ID);
    await api.storeEntry(ENTRY_ID, 1, { iv, ciphertext });
    await api.setKey(0, { kdf: { algorithm: 'PBKDF2-SHA256', iterations: 1_000_000, salt }, wrapIv, wrappedKey });
    await api.pair('ABCD-EFGH', 'Chrome').catch(() => undefined);
    await api.reserveEntry('instagram').catch(() => undefined);
    await api.getVault().catch(() => undefined);
    const signals = calls.map((call) => call.init.signal);
    expect(signals.length).toBe(6);
    expect(signals.every((signal) => signal instanceof AbortSignal && !signal.aborted)).toBe(true);
    expect(new Set(signals).size).toBe(6);
    expect(API_TIMEOUT_MS).toBe(15_000);
  });
});

describe('vault api: routes and bodies', () => {
  it('reads the vault and turns the Base64 fields into bytes', async () => {
    const { fetchFn } = fakeFetch(200, initializedVault);
    const view = await new VaultApi(ORIGIN, TOKEN, fetchFn).getVault();
    expect(view.vaultId).toBe(VAULT_ID);
    expect(view.initialized).toBe(true);
    expect(view.keyVersion).toBe(2);
    expect(view.wrapped?.kdf.algorithm).toBe('PBKDF2-SHA256');
    expect(view.wrapped?.kdf.iterations).toBe(1_000_000);
    expect(view.wrapped?.kdf.salt).toBeInstanceOf(Uint8Array);
    expect([...(view.wrapped?.kdf.salt ?? [])]).toEqual([...salt]);
    expect([...(view.wrapped?.wrapIv ?? [])]).toEqual([...wrapIv]);
    expect([...(view.wrapped?.wrappedKey ?? [])]).toEqual([...wrappedKey]);
    expect(view.entries.length).toBe(2);
    expect(view.entries[0]?.id).toBe(ENTRY_ID);
    expect(view.entries[0]?.serviceKey).toBe('instagram');
    expect(view.entries[0]?.version).toBe(3);
    expect([...(view.entries[0]?.encrypted?.iv ?? [])]).toEqual([...iv]);
    expect([...(view.entries[0]?.encrypted?.ciphertext ?? [])]).toEqual([...ciphertext]);
    expect(view.entries[1]).toEqual({ id: OTHER_ENTRY_ID, serviceKey: 'discord', version: 0, encrypted: null });
  });

  it('reads a vault without a key', async () => {
    const { fetchFn } = fakeFetch(200, { vaultId: VAULT_ID, initialized: false, keyVersion: 0, kdfAlgorithm: 'PBKDF2-SHA256', entries: [] });
    expect(await new VaultApi(ORIGIN, TOKEN, fetchFn).getVault()).toEqual({ vaultId: VAULT_ID, initialized: false, keyVersion: 0, wrapped: null, entries: [] });
  });

  it('stores the wrapped key as Base64 with the expected version', async () => {
    const { calls, fetchFn } = fakeFetch(204);
    await new VaultApi(ORIGIN, TOKEN, fetchFn).setKey(0, { kdf: { algorithm: 'PBKDF2-SHA256', iterations: 1_000_000, salt }, wrapIv, wrappedKey });
    const [call] = calls;
    expect(call?.url).toBe(`${ORIGIN}/api/vault/device/vault/key`);
    expect(call?.init.method).toBe('PUT');
    expect(headersOf(call)).toEqual({ 'X-Distill-Request': '1', Authorization: `Bearer ${TOKEN}`, 'Content-Type': 'application/json' });
    expect(JSON.parse(String(call?.init.body))).toEqual({
      expectedKeyVersion: 0,
      kdf: { algorithm: 'PBKDF2-SHA256', iterations: 1_000_000, salt: toBase64(salt) },
      wrapIv: toBase64(wrapIv),
      wrappedKey: toBase64(wrappedKey),
    });
  });

  it('reserves an entry id for a service key', async () => {
    const { calls, fetchFn } = fakeFetch(201, { entryId: ENTRY_ID });
    expect(await new VaultApi(ORIGIN, TOKEN, fetchFn).reserveEntry('instagram')).toBe(ENTRY_ID);
    expect(calls[0]?.url).toBe(`${ORIGIN}/api/vault/device/entries`);
    expect(calls[0]?.init.method).toBe('POST');
    expect(JSON.parse(String(calls[0]?.init.body))).toEqual({ serviceKey: 'instagram' });
  });

  it('stores an entry as Base64 under its id', async () => {
    const { calls, fetchFn } = fakeFetch(204);
    await new VaultApi(ORIGIN, TOKEN, fetchFn).storeEntry(ENTRY_ID, 4, { iv, ciphertext });
    expect(calls[0]?.url).toBe(`${ORIGIN}/api/vault/device/entries/${ENTRY_ID}`);
    expect(calls[0]?.init.method).toBe('PUT');
    expect(JSON.parse(String(calls[0]?.init.body))).toEqual({ version: 4, iv: toBase64(iv), ciphertext: toBase64(ciphertext) });
  });

  it('deletes an entry by id', async () => {
    const { calls, fetchFn } = fakeFetch(204);
    await new VaultApi(ORIGIN, TOKEN, fetchFn).deleteEntry(ENTRY_ID);
    expect(calls[0]?.url).toBe(`${ORIGIN}/api/vault/device/entries/${ENTRY_ID}`);
    expect(calls[0]?.init.method).toBe('DELETE');
    expect(calls[0]?.init.body).toBeUndefined();
  });

  it('never puts anything but a GUID into a path', async () => {
    const { calls, fetchFn } = fakeFetch(204);
    const api = new VaultApi(ORIGIN, TOKEN, fetchFn);
    expect((await failure(api.deleteEntry('../vault/key'))).code).toBe('invalid');
    expect((await failure(api.storeEntry('x/../../notes', 1, { iv, ciphertext }))).code).toBe('invalid');
    expect(calls.length).toBe(0);
  });
});

describe('vault api: byte lengths', () => {
  const entry = initializedVault.entries[0];

  it.each([
    ['a salt of 15 bytes', { kdfSalt: toBase64(new Uint8Array(15)) }],
    ['a salt of 17 bytes', { kdfSalt: toBase64(new Uint8Array(17)) }],
    ['a wrap nonce of 11 bytes', { wrapIv: toBase64(new Uint8Array(11)) }],
    ['a wrapped key of 47 bytes', { wrappedKey: toBase64(new Uint8Array(47)) }],
    ['a wrapped key of 49 bytes', { wrappedKey: toBase64(new Uint8Array(49)) }],
  ])('refuses a vault with %s as a server failure', async (_name, change) => {
    const { fetchFn } = fakeFetch(200, { ...initializedVault, ...change });
    expect((await failure(new VaultApi(ORIGIN, TOKEN, fetchFn).getVault())).code).toBe('server');
  });

  it.each([
    ['a nonce of 11 bytes', { iv: toBase64(new Uint8Array(11)) }],
    ['a nonce of 13 bytes', { iv: toBase64(new Uint8Array(13)) }],
    ['a ciphertext of 16 bytes', { ciphertext: toBase64(new Uint8Array(16)) }],
    ['a ciphertext of 4097 bytes', { ciphertext: toBase64(new Uint8Array(4097)) }],
  ])('keeps an entry with %s without its content, so it can still be listed, replaced and deleted', async (_name, change) => {
    const second = { id: DEVICE_ID, serviceKey: 'github', version: 1, iv: toBase64(iv), ciphertext: toBase64(ciphertext) };
    const { fetchFn } = fakeFetch(200, { ...initializedVault, entries: [{ ...entry, ...change }, second] });
    const view = await new VaultApi(ORIGIN, TOKEN, fetchFn).getVault();
    expect(view.entries).toEqual([
      { id: ENTRY_ID, serviceKey: 'instagram', version: 3, encrypted: null },
      { id: DEVICE_ID, serviceKey: 'github', version: 1, encrypted: { iv, ciphertext } },
    ]);
  });

  it.each([
    ['the shortest ciphertext', 17],
    ['the longest ciphertext', 4096],
  ])('reads an entry with %s', async (_name, length) => {
    const bytes = new Uint8Array(length).fill(5);
    const { fetchFn } = fakeFetch(200, { ...initializedVault, entries: [{ ...entry, ciphertext: toBase64(bytes) }] });
    expect((await new VaultApi(ORIGIN, TOKEN, fetchFn).getVault()).entries[0]?.encrypted).toEqual({ iv, ciphertext: bytes });
  });

  it.each([
    ['a nonce of 11 bytes', { iv: new Uint8Array(11), ciphertext }],
    ['a ciphertext of 16 bytes', { iv, ciphertext: new Uint8Array(16) }],
    ['a ciphertext of 4097 bytes', { iv, ciphertext: new Uint8Array(4097) }],
  ])('sends no entry with %s', async (_name, encrypted) => {
    const { calls, fetchFn } = fakeFetch(204);
    expect((await failure(new VaultApi(ORIGIN, TOKEN, fetchFn).storeEntry(ENTRY_ID, 1, encrypted))).code).toBe('invalid');
    expect(calls.length).toBe(0);
  });

  it.each([
    ['a salt of 15 bytes', { kdf: { algorithm: 'PBKDF2-SHA256', iterations: 1_000_000, salt: new Uint8Array(15) }, wrapIv, wrappedKey }],
    ['a wrap nonce of 13 bytes', { kdf: { algorithm: 'PBKDF2-SHA256', iterations: 1_000_000, salt }, wrapIv: new Uint8Array(13), wrappedKey }],
    ['a wrapped key of 32 bytes', { kdf: { algorithm: 'PBKDF2-SHA256', iterations: 1_000_000, salt }, wrapIv, wrappedKey: new Uint8Array(32) }],
  ])('sends no wrapped key with %s', async (_name, wrapped) => {
    const { calls, fetchFn } = fakeFetch(204);
    expect((await failure(new VaultApi(ORIGIN, TOKEN, fetchFn).setKey(0, wrapped))).code).toBe('invalid');
    expect(calls.length).toBe(0);
  });
});

describe('vault api: failures', () => {
  it.each([
    [401, 'unauthorized'],
    [403, 'forbidden'],
    [404, 'not-found'],
    [409, 'conflict'],
    [400, 'invalid'],
    [413, 'too-large'],
    [500, 'server'],
    [302, 'server'],
    [418, 'server'],
  ])('maps status %d to %s', async (status, code) => {
    const { fetchFn } = fakeFetch(status);
    expect((await failure(new VaultApi(ORIGIN, TOKEN, fetchFn).getVault())).code).toBe(code);
  });

  it('carries the refusal word of the server and nothing else of the body', async () => {
    for (const [status, word] of [[403, 'CodeInvalid'], [409, 'VersionConflict'], [400, 'ParametersInvalid']] as const) {
      const { fetchFn } = fakeFetch(status, { result: word, detail: 'internal detail', token: TOKEN });
      const error = await failure(new VaultApi(ORIGIN, TOKEN, fetchFn).reserveEntry('instagram'));
      expect(error.result).toBe(word);
      expect(error.message).toBe(error.code);
      expect(JSON.stringify(error)).not.toContain('internal detail');
      expect(JSON.stringify(error)).not.toContain(TOKEN);
      expect(String(error.stack)).not.toContain(TOKEN);
    }
  });

  it('ignores a refusal word that is not a plain word', async () => {
    for (const body of [{ result: '<img src=x onerror=alert(1)>' }, { result: 5 }, { result: 'x'.repeat(65) }, 'not json', [1], null]) {
      const { fetchFn } = fakeFetch(409, body === null ? undefined : body);
      expect((await failure(new VaultApi(ORIGIN, TOKEN, fetchFn).reserveEntry('instagram'))).result).toBeNull();
    }
  });

  it('reports a rejected fetch (no network, or a redirect) as a network failure without detail', async () => {
    const fetchFn = (async () => {
      throw new TypeError(`Failed to fetch with ${TOKEN}`);
    }) as typeof fetch;
    const error = await failure(new VaultApi(ORIGIN, TOKEN, fetchFn).getVault());
    expect(error.code).toBe('network');
    expect(error.result).toBeNull();
    expect(error.message).toBe('network');
    expect(error.cause).toBeUndefined();
  });

  it.each([
    ['a vault id that is no GUID', { ...initializedVault, vaultId: 'vault-1' }],
    ['an entry id that is no GUID', { ...initializedVault, entries: [{ ...initializedVault.entries[0], id: '../x' }] }],
    ['a key version that is no whole number', { ...initializedVault, keyVersion: 1.5 }],
    ['a negative entry version', { ...initializedVault, entries: [{ ...initializedVault.entries[0], version: -1 }] }],
    ['a salt that is not Base64', { ...initializedVault, kdfSalt: 'not base64!' }],
    ['an initialised vault without a wrapped key', { ...initializedVault, wrappedKey: null }],
    ['iterations given as text', { ...initializedVault, kdfIterations: '1000000' }],
    ['a stored entry without ciphertext', { ...initializedVault, entries: [{ ...initializedVault.entries[0], ciphertext: null }] }],
    ['entries that are no list', { ...initializedVault, entries: {} }],
    ['no object at all', 'plain text'],
  ])('treats %s as a server failure', async (_name, body) => {
    const { fetchFn } = fakeFetch(200, body);
    expect((await failure(new VaultApi(ORIGIN, TOKEN, fetchFn).getVault())).code).toBe('server');
  });

  it('treats a pairing or reservation answer of the wrong shape as a server failure', async () => {
    expect((await failure(new VaultApi(ORIGIN, null, fakeFetch(201, { deviceId: 'x', plainKey: TOKEN }).fetchFn).pair('c', 'n'))).code).toBe('server');
    expect((await failure(new VaultApi(ORIGIN, null, fakeFetch(201, { deviceId: DEVICE_ID, plainKey: 'other_token' }).fetchFn).pair('c', 'n'))).code).toBe('server');
    expect((await failure(new VaultApi(ORIGIN, null, fakeFetch(201, { deviceId: DEVICE_ID }).fetchFn).pair('c', 'n'))).code).toBe('server');
    expect((await failure(new VaultApi(ORIGIN, TOKEN, fakeFetch(201, { entryId: 'x' }).fetchFn).reserveEntry('instagram'))).code).toBe('server');
  });

  it('drops an entry whose service key the extension does not know', async () => {
    const entries = [...initializedVault.entries, { id: DEVICE_ID, serviceKey: 'telegram', version: 1, iv: toBase64(iv), ciphertext: toBase64(ciphertext) }];
    const { fetchFn } = fakeFetch(200, { ...initializedVault, entries });
    const view = await new VaultApi(ORIGIN, TOKEN, fetchFn).getVault();
    expect(view.entries.map((entry) => entry.serviceKey)).toEqual(['instagram', 'discord']);
  });
});
