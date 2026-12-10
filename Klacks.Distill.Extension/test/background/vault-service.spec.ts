// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { VaultApiError } from '../../src/api/vault-api-error.js';
import { LockController } from '../../src/background/lock-controller.js';
import type { Pairing } from '../../src/background/pairing.interface.js';
import { loadPairing, savePairing } from '../../src/background/session-store.js';
import { UnlockBackoff } from '../../src/background/unlock-backoff.js';
import { VaultService } from '../../src/background/vault-service.js';
import { toBase64 } from '../../src/crypto/base64.js';
import type { CreatedVault } from '../../src/crypto/created-vault.interface.js';
import { createVault, decryptEntry, encryptEntry, unlockVault } from '../../src/crypto/vault-crypto.js';
import { KDF_MIN_ITERATIONS } from '../../src/shared/limits.js';
import { FakeChrome } from '../fakes/fake-chrome.js';
import { FakeVaultServer } from '../fakes/fake-vault-api.js';

const START = 1_800_000_000_000;
const PASSWORD = 'correct horse battery staple';
const NEW_PASSWORD = 'a completely new vault password';
const VAULT_ID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const DISTILL = 'http://127.0.0.1:5080';
const DISTILL_PATTERN = 'http://127.0.0.1/*';
const LOGIN_URL = 'https://www.instagram.com/accounts/login/';
const pairing: Pairing = { distillOrigin: DISTILL, deviceId: '7c9e6679-7425-40de-944b-e07fc1f90ae7', token: 'distill_vault_0123456789abcdef', invalid: false };
const LOGIN_ORIGIN = 'https://www.instagram.com';
const HELP_ORIGIN = 'https://help.instagram.com';
const draft = { serviceKey: 'instagram', loginUrl: LOGIN_URL, username: 'owner@example.ch', password: 'S3cret!-pass', siteOrigins: [] as string[] };

let prepared: CreatedVault;
let fake: FakeChrome;
let server: FakeVaultServer;
let lock: LockController;
let backoff: UnlockBackoff;
let service: VaultService;
let time: number;

beforeAll(async () => {
  prepared = await createVault(PASSWORD, VAULT_ID, KDF_MIN_ITERATIONS);
});

beforeEach(() => {
  fake = new FakeChrome();
  server = new FakeVaultServer();
  server.vaultId = VAULT_ID;
  time = START;
  lock = new LockController(fake.api);
  backoff = new UnlockBackoff(fake.api, () => time);
  service = new VaultService(fake.api, lock, backoff, server.connect, KDF_MIN_ITERATIONS, () => time);
});

afterEach(() => {
  vi.restoreAllMocks();
  const stored = `${fake.storage.local.json()}`;
  expect(stored).not.toContain(toBase64(prepared.rawKey));
  expect(stored).not.toContain(PASSWORD);
  expect(stored).not.toContain(draft.password);
});

async function givenPaired(): Promise<void> {
  await savePairing(fake.api, pairing);
}

function givenInitialized(): void {
  server.wrapped = structuredClone(prepared.wrapped);
  server.keyVersion = 1;
}

async function givenUnlocked(): Promise<void> {
  await givenPaired();
  givenInitialized();
  await lock.unlock({ vaultId: VAULT_ID, keyVersion: 1, rawKeyB64: toBase64(prepared.rawKey) });
}

async function givenEntry(serviceKey: string, loginUrl: string, version: number = 1): Promise<string> {
  const id = crypto.randomUUID();
  const secret = { loginUrl, username: draft.username, password: draft.password, siteOrigins: [new URL(loginUrl).origin] };
  const encrypted = await encryptEntry(prepared.rawKey, { vaultId: VAULT_ID, entryId: id, version, serviceKey }, secret);
  server.entries.push({ id, serviceKey, version, encrypted });
  return id;
}

describe('vault service: pairing', () => {
  it('1. pairs without a token, stores the pairing in local storage and registers the Distill page script', async () => {
    fake.permissions.granted.add(DISTILL_PATTERN);
    const answer = await service.pair(`${DISTILL}/settings`, ' ABCD-EFGH ', ' Chrome ');
    expect(answer).toEqual({ ok: true });
    expect(server.calls).toEqual(['pair:ABCD-EFGH:Chrome']);
    expect(server.origins).toEqual([DISTILL]);
    expect(server.tokens).toEqual([null]);
    expect(fake.storage.local.dump()['pairing']).toEqual(pairing);
    expect([...fake.scripting.registered.values()]).toEqual([
      { id: 'distill-page', matches: [DISTILL_PATTERN], js: ['content/distill-page.js'], runAt: 'document_idle' },
    ]);
  });

  it('refuses an address that is not a Distill address, and one the browser was not allowed to reach', async () => {
    expect(await service.pair('http://192.168.1.5:5080', 'ABCD-EFGH', 'Chrome')).toEqual({ ok: false, error: 'invalid-address' });
    expect(await service.pair(DISTILL, 'ABCD-EFGH', 'Chrome')).toEqual({ ok: false, error: 'missing-permission' });
    expect(server.calls).toEqual([]);
    expect(await loadPairing(fake.api)).toBeNull();
  });

  it('refuses an empty or overlong code or name before any request', async () => {
    fake.permissions.granted.add(DISTILL_PATTERN);
    expect(await service.pair(DISTILL, '  ', 'Chrome')).toEqual({ ok: false, error: 'invalid-message' });
    expect(await service.pair(DISTILL, 'ABCD-EFGH', '')).toEqual({ ok: false, error: 'invalid-message' });
    expect(await service.pair(DISTILL, 'A'.repeat(33), 'Chrome')).toEqual({ ok: false, error: 'invalid-message' });
    expect(await service.pair(DISTILL, 'ABCD-EFGH', 'n'.repeat(61))).toEqual({ ok: false, error: 'invalid-message' });
    expect(server.calls).toEqual([]);
  });

  it('passes on the refusal word of the server and stores nothing', async () => {
    fake.permissions.granted.add(DISTILL_PATTERN);
    server.failNext = new VaultApiError('forbidden', 'CodeInvalid');
    expect(await service.pair(DISTILL, 'ABCD-EFGH', 'Chrome')).toEqual({ ok: false, error: 'CodeInvalid' });
    expect(await loadPairing(fake.api)).toBeNull();
    expect(fake.scripting.registered.size).toBe(0);
  });

  it('locks when the browser is paired again, because the key may belong to another vault', async () => {
    await givenUnlocked();
    fake.permissions.granted.add(DISTILL_PATTERN);
    await service.pair(DISTILL, 'ABCD-EFGH', 'Chrome');
    expect(await lock.current()).toBeNull();
  });

  it('forgets the pairing, locks and removes the Distill page script', async () => {
    await givenUnlocked();
    fake.permissions.granted.add(DISTILL_PATTERN);
    await service.reconcileContentScript();
    expect(await service.forget()).toEqual({ ok: true });
    expect(await loadPairing(fake.api)).toBeNull();
    expect(await lock.current()).toBeNull();
    expect(fake.scripting.registered.size).toBe(0);
  });

  it('9. keeps the Distill page script registered exactly while pairing and permission exist', async () => {
    await service.reconcileContentScript();
    expect(fake.scripting.registered.size).toBe(0);
    await givenPaired();
    await service.reconcileContentScript();
    expect(fake.scripting.registered.size).toBe(0);
    fake.permissions.granted.add(DISTILL_PATTERN);
    await service.reconcileContentScript();
    await service.reconcileContentScript();
    expect([...fake.scripting.registered.keys()]).toEqual(['distill-page']);
    await savePairing(fake.api, { ...pairing, distillOrigin: 'https://distill.example.ch' });
    fake.permissions.granted.add('https://distill.example.ch/*');
    await service.reconcileContentScript();
    expect(fake.scripting.registered.get('distill-page')?.matches).toEqual(['https://distill.example.ch/*']);
    fake.permissions.granted.clear();
    await service.reconcileContentScript();
    expect(fake.scripting.registered.size).toBe(0);
  });

  it('never registers the page script for all frames or in the page\'s own world', async () => {
    await givenPaired();
    fake.permissions.granted.add(DISTILL_PATTERN);
    await service.reconcileContentScript();
    expect(Object.keys(fake.scripting.registered.get('distill-page') ?? {}).sort()).toEqual(['id', 'js', 'matches', 'runAt']);
  });
});

describe('vault service: status', () => {
  it('tells unpaired, refused pairing, locked and unlocked apart without asking the server', async () => {
    expect(await service.status(false)).toEqual({ state: 'unpaired', distillOrigin: null, initialized: null, backoffMs: 0 });
    await savePairing(fake.api, { ...pairing, invalid: true });
    expect((await service.status(false)).state).toBe('pairing-invalid');
    await givenPaired();
    expect(await service.status(false)).toEqual({ state: 'locked', distillOrigin: DISTILL, initialized: null, backoffMs: 0 });
    await givenUnlocked();
    expect((await service.status(false)).state).toBe('unlocked');
    expect(server.calls).toEqual([]);
  });

  it('asks the server whether a vault password exists when the page wants to know', async () => {
    await givenPaired();
    expect((await service.status(true)).initialized).toBe(false);
    givenInitialized();
    expect((await service.status(true)).initialized).toBe(true);
    server.failNext = new VaultApiError('network');
    expect((await service.status(true)).initialized).toBeNull();
  });

  it('marks the pairing as refused when the server no longer accepts the token', async () => {
    await givenPaired();
    server.failNext = new VaultApiError('unauthorized');
    expect((await service.status(true)).state).toBe('pairing-invalid');
    expect((await loadPairing(fake.api))?.invalid).toBe(true);
  });
});

describe('vault service: vault password', () => {
  it('2. creates the vault key, stores it wrapped as version 1 and stays unlocked', async () => {
    await givenPaired();
    const answer = await service.createVault(PASSWORD);
    expect(answer.ok).toBe(true);
    expect(server.calls).toEqual(['getVault', 'setKey:0']);
    expect(server.tokens).toEqual([pairing.token]);
    expect(server.wrapped?.kdf.iterations).toBe(KDF_MIN_ITERATIONS);
    const session = await lock.current();
    expect(session?.vaultId).toBe(VAULT_ID);
    expect(session?.keyVersion).toBe(1);
    const rawKey = await unlockVault(PASSWORD, VAULT_ID, server.wrapped ?? prepared.wrapped);
    expect(toBase64(rawKey)).toBe(session?.rawKeyB64);
  });

  it('2. answers needs-unlock when another browser set the password first', async () => {
    await givenPaired();
    server.failNext = new VaultApiError('conflict', 'VersionConflict');
    server.failOn = 'setKey';
    expect(await service.createVault(PASSWORD)).toEqual({ ok: false, error: 'needs-unlock' });
    expect(await lock.current()).toBeNull();
  });

  it('2. never overwrites an existing vault key', async () => {
    await givenPaired();
    givenInitialized();
    const deriveKey = vi.spyOn(crypto.subtle, 'deriveKey');
    expect(await service.createVault(NEW_PASSWORD)).toEqual({ ok: false, error: 'needs-unlock' });
    expect(server.count('setKey')).toBe(0);
    expect(deriveKey).not.toHaveBeenCalled();
  });

  it('3. refuses a short vault password before any derivation or request', async () => {
    await givenPaired();
    const deriveKey = vi.spyOn(crypto.subtle, 'deriveKey');
    expect(await service.createVault('elevenchars')).toEqual({ ok: false, error: 'password-too-short' });
    expect(await service.changePassword(PASSWORD, 'elevenchars')).toEqual({ ok: false, error: 'password-too-short' });
    expect(deriveKey).not.toHaveBeenCalled();
    expect(server.calls).toEqual([]);
  });

  it('unlocks with the right password and reports how long the derivation took', async () => {
    await givenPaired();
    givenInitialized();
    const answer = await service.unlock(PASSWORD);
    expect(answer.ok).toBe(true);
    expect(typeof answer.durationMs).toBe('number');
    expect(await lock.current()).toEqual({ vaultId: VAULT_ID, keyVersion: 1, rawKeyB64: toBase64(prepared.rawKey) });
  });

  it('4. refuses the sixth attempt after five wrong passwords without deriving', async () => {
    await givenPaired();
    givenInitialized();
    const deriveKey = vi.spyOn(crypto.subtle, 'deriveKey');
    for (let attempt = 1; attempt <= 4; attempt += 1) {
      expect(await service.unlock(`wrong password ${attempt}`)).toEqual({ ok: false, error: 'wrong-password', retryAfterMs: 0 });
    }
    expect(await service.unlock('wrong password 5')).toEqual({ ok: false, error: 'wrong-password', retryAfterMs: 60_000 });
    expect(deriveKey).toHaveBeenCalledTimes(5);
    expect(await service.unlock(PASSWORD)).toEqual({ ok: false, error: 'backoff', retryAfterMs: 60_000 });
    expect(await service.changePassword(PASSWORD, NEW_PASSWORD)).toEqual({ ok: false, error: 'backoff', retryAfterMs: 60_000 });
    expect(deriveKey).toHaveBeenCalledTimes(5);
    expect(await lock.current()).toBeNull();
    time = START + 60_000;
    expect((await service.unlock(PASSWORD)).ok).toBe(true);
  });

  it('4. counts wrong passwords that arrive at the same moment one by one, and derives for none once unlocking is blocked', async () => {
    await givenPaired();
    givenInitialized();
    const deriveKey = vi.spyOn(crypto.subtle, 'deriveKey');
    const attempts = [1, 2, 3, 4, 5, 6, 7].map((attempt) => service.unlock(`wrong password ${attempt}`));
    attempts.push(service.changePassword('wrong old password', NEW_PASSWORD));
    const answers = await Promise.all(attempts);
    expect(answers.map((answer) => answer.error)).toEqual([
      'wrong-password',
      'wrong-password',
      'wrong-password',
      'wrong-password',
      'wrong-password',
      'backoff',
      'backoff',
      'backoff',
    ]);
    expect(deriveKey).toHaveBeenCalledTimes(5);
    expect(fake.storage.local.dump()['unlockBackoff']).toEqual({ failures: 5, blockedUntil: START + 60_000 });
  });

  it('4. blocks twice as long after the next wrong password, also when it comes with a password change', async () => {
    await givenUnlocked();
    for (let attempt = 1; attempt <= 5; attempt += 1) await service.unlock(`wrong password ${attempt}`);
    time = START + 60_000;
    expect(await service.changePassword('wrong old password', NEW_PASSWORD)).toEqual({ ok: false, error: 'wrong-password', retryAfterMs: 120_000 });
    time = START + 180_000;
    expect((await service.unlock(PASSWORD)).ok).toBe(true);
    expect(fake.storage.local.dump()['unlockBackoff']).toEqual({ failures: 0, blockedUntil: 0 });
  });

  it('4. keeps taking attempts in turn after one of them failed for another reason', async () => {
    await givenPaired();
    givenInitialized();
    server.failNext = new VaultApiError('network');
    const answers = await Promise.all([service.unlock(PASSWORD), service.unlock(PASSWORD)]);
    expect(answers.map((answer) => answer.error ?? 'ok')).toEqual(['network', 'ok']);
  });

  it('4. keeps taking attempts in turn after one of them broke off, for example because the storage could not be read', async () => {
    await givenPaired();
    givenInitialized();
    const read = fake.storage.local.get;
    let broken = true;
    fake.storage.local.get = async (keys) => {
      if (broken) {
        broken = false;
        throw new Error('storage is not available');
      }
      return read(keys);
    };
    const first = service.unlock(PASSWORD);
    const second = service.unlock(PASSWORD);
    await expect(first).rejects.toThrow('storage is not available');
    expect((await second).ok).toBe(true);
  });

  it('refuses weak derivation parameters from the server without deriving and without counting a wrong password', async () => {
    await givenPaired();
    givenInitialized();
    if (server.wrapped !== null) server.wrapped.kdf.iterations = 1_000;
    const deriveKey = vi.spyOn(crypto.subtle, 'deriveKey');
    const importKey = vi.spyOn(crypto.subtle, 'importKey');
    expect(await service.unlock(PASSWORD)).toEqual({ ok: false, error: 'kdf-rejected' });
    expect(deriveKey).not.toHaveBeenCalled();
    expect(importKey).not.toHaveBeenCalled();
    expect(fake.storage.local.dump()['unlockBackoff']).toBeUndefined();
  });

  it('cannot unlock a vault that has no password yet', async () => {
    await givenPaired();
    expect(await service.unlock(PASSWORD)).toEqual({ ok: false, error: 'vault-not-initialized' });
  });

  it('5. changes the password by re-wrapping the same vault key under the next key version', async () => {
    await givenUnlocked();
    expect(await service.changePassword(PASSWORD, NEW_PASSWORD)).toEqual({ ok: true });
    expect(server.calls).toEqual(['getVault', 'setKey:1']);
    expect(server.keyVersion).toBe(2);
    expect(await lock.current()).toEqual({ vaultId: VAULT_ID, keyVersion: 2, rawKeyB64: toBase64(prepared.rawKey) });
    const rawKey = await unlockVault(NEW_PASSWORD, VAULT_ID, server.wrapped ?? prepared.wrapped);
    expect([...rawKey]).toEqual([...prepared.rawKey]);
  });

  it('5. does not change the password when the old one is wrong', async () => {
    await givenUnlocked();
    expect(await service.changePassword('not the old password', NEW_PASSWORD)).toEqual({ ok: false, error: 'wrong-password', retryAfterMs: 0 });
    expect(server.count('setKey')).toBe(0);
  });
});

describe('vault service: entries', () => {
  it('6. reserves an id for a new service key and stores version 1 under it', async () => {
    await givenUnlocked();
    expect(await service.saveEntry(draft)).toEqual({ ok: true });
    const [entry] = server.entries;
    expect(server.calls).toEqual(['getVault', 'reserveEntry:instagram', `storeEntry:${entry?.id ?? ''}:1`]);
    expect(entry?.version).toBe(1);
    const context = { vaultId: VAULT_ID, entryId: entry?.id ?? '', version: 1, serviceKey: 'instagram' };
    expect(await decryptEntry(prepared.rawKey, context, entry?.encrypted ?? { iv: new Uint8Array(), ciphertext: new Uint8Array() })).toEqual({
      loginUrl: draft.loginUrl,
      username: draft.username,
      password: draft.password,
      siteOrigins: [LOGIN_ORIGIN],
    });
  });

  it('6. stores the next version of an existing entry without reserving', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL, 3);
    expect(await service.saveEntry({ ...draft, username: 'other@example.ch' })).toEqual({ ok: true });
    expect(server.calls).toEqual(['getVault', `storeEntry:${id}:4`]);
  });

  it('6. resumes an entry that was reserved but never stored', async () => {
    await givenUnlocked();
    const id = crypto.randomUUID();
    server.entries.push({ id, serviceKey: 'instagram', version: 0, encrypted: null });
    expect(await service.saveEntry(draft)).toEqual({ ok: true });
    expect(server.calls).toEqual(['getVault', `storeEntry:${id}:1`]);
  });

  it('6. keeps the old password when the field is left empty', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    expect(await service.saveEntry({ ...draft, username: 'renamed@example.ch', password: '' })).toEqual({ ok: true });
    const entry = server.entries[0];
    const secret = await decryptEntry(prepared.rawKey, { vaultId: VAULT_ID, entryId: id, version: 2, serviceKey: 'instagram' }, entry?.encrypted ?? { iv: new Uint8Array(), ciphertext: new Uint8Array() });
    expect(secret).toEqual({ loginUrl: LOGIN_URL, username: 'renamed@example.ch', password: draft.password, siteOrigins: [LOGIN_ORIGIN] });
  });

  it.each([
    ['a login address on another origin', { loginUrl: 'https://login.evil.example/accounts/login/' }],
    ['another path of the same login origin', { loginUrl: 'https://www.instagram.com/accounts/signin/' }],
    ['a further site', { siteOrigins: [HELP_ORIGIN] }],
  ])('6. asks for the password again when the entry gets %s, and stores nothing without it', async (_name, change) => {
    await givenUnlocked();
    await givenEntry('instagram', LOGIN_URL);
    expect(await service.saveEntry({ ...draft, ...change, password: '' })).toEqual({ ok: false, error: 'password-required' });
    expect(server.count('storeEntry')).toBe(0);
    expect(await service.saveEntry({ ...draft, ...change })).toEqual({ ok: true });
    expect(server.count('storeEntry')).toBe(1);
  });

  it('6. asks for the password again when a site of the entry is taken away', async () => {
    await givenUnlocked();
    expect(await service.saveEntry({ ...draft, siteOrigins: [HELP_ORIGIN] })).toEqual({ ok: true });
    expect(await service.saveEntry({ ...draft, siteOrigins: [], password: '' })).toEqual({ ok: false, error: 'password-required' });
    expect(server.count('storeEntry')).toBe(1);
  });

  it('6. keeps the old password when the same sites are given again in another form or order', async () => {
    await givenUnlocked();
    const sites = [HELP_ORIGIN, 'https://about.instagram.com'];
    expect(await service.saveEntry({ ...draft, siteOrigins: sites })).toEqual({ ok: true });
    const again = ['https://about.instagram.com/x?y=1', `${HELP_ORIGIN}/`, LOGIN_ORIGIN];
    expect(await service.saveEntry({ ...draft, username: 'renamed@example.ch', siteOrigins: again, password: '' })).toEqual({ ok: true });
    expect(server.count('storeEntry')).toBe(2);
  });

  it('6. refuses a login that is too large for one entry as invalid, before a place is reserved for it', async () => {
    await givenUnlocked();
    const wide = '€';
    const sites = [1, 2, 3, 4, 5, 6, 7].map((site) => `https://a-rather-long-host-name-number-${site}.instagram.com`);
    const large = { ...draft, username: wide.repeat(256), password: wide.repeat(1024), siteOrigins: sites };
    expect(await service.saveEntry(large)).toEqual({ ok: false, error: 'invalid-entry' });
    expect(server.count('reserveEntry')).toBe(0);
    expect(server.entries).toEqual([]);
    expect(await service.saveEntry({ ...large, siteOrigins: [] })).toEqual({ ok: true });
  });

  it('6. needs a password for a new entry', async () => {
    await givenUnlocked();
    expect(await service.saveEntry({ ...draft, password: '' })).toEqual({ ok: false, error: 'invalid-entry' });
    expect(server.count('reserveEntry')).toBe(0);
  });

  it.each([
    ['an unknown service key', { ...draft, serviceKey: 'telegram' }],
    ['a plain http login address', { ...draft, loginUrl: 'http://www.instagram.com/accounts/login/' }],
    ['a script address', { ...draft, loginUrl: 'javascript:alert(1)' }],
    ['an empty username', { ...draft, username: '' }],
    ['an overlong username', { ...draft, username: 'u'.repeat(257) }],
    ['an overlong password', { ...draft, password: 'p'.repeat(1025) }],
    ['a plain http site', { ...draft, siteOrigins: ['http://help.instagram.com'] }],
    ['a site that is no address', { ...draft, siteOrigins: ['instagram'] }],
    ['a site with credentials', { ...draft, siteOrigins: ['https://user:pw@help.instagram.com'] }],
    ['more sites than allowed', { ...draft, siteOrigins: Array.from({ length: 8 }, (_unused, index) => `https://site${index}.example`) }],
  ])('7. refuses %s before any request', async (_name, invalid) => {
    await givenUnlocked();
    expect(await service.saveEntry(invalid)).toEqual({ ok: false, error: 'invalid-entry' });
    expect(server.calls).toEqual([]);
  });

  it('6. stores the sites of the service as exact origins, the login origin first, each once', async () => {
    await givenUnlocked();
    const siteOrigins = ['https://help.instagram.com/article/1?x=1', LOGIN_ORIGIN, HELP_ORIGIN, 'https://about.instagram.com'];
    expect(await service.saveEntry({ ...draft, siteOrigins })).toEqual({ ok: true });
    const [entry] = server.entries;
    const context = { vaultId: VAULT_ID, entryId: entry?.id ?? '', version: 1, serviceKey: 'instagram' };
    const secret = await decryptEntry(prepared.rawKey, context, entry?.encrypted ?? { iv: new Uint8Array(), ciphertext: new Uint8Array() });
    expect(secret.siteOrigins).toEqual([LOGIN_ORIGIN, HELP_ORIGIN, 'https://about.instagram.com']);
  });

  it('passes on a refusal of the server', async () => {
    await givenUnlocked();
    server.failNext = new VaultApiError('conflict', 'TooManyEntries');
    server.failOn = 'reserveEntry';
    expect(await service.saveEntry(draft)).toEqual({ ok: false, error: 'TooManyEntries' });
  });

  it('8. deletes an entry on the server', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    expect(await service.deleteEntry(id)).toEqual({ ok: true });
    expect(server.entries).toEqual([]);
    expect(await service.deleteEntry('not-a-guid')).toEqual({ ok: false, error: 'invalid-message' });
  });

  it('lists entries with service, address and username and never with a password', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    server.entries.push({ id: crypto.randomUUID(), serviceKey: 'discord', version: 0, encrypted: null });
    const answer = await service.listEntries();
    expect(answer).toEqual({
      ok: true,
      entries: [{ id, serviceKey: 'instagram', loginUrl: LOGIN_URL, loginOrigin: LOGIN_ORIGIN, username: draft.username, siteOrigins: [LOGIN_ORIGIN] }],
    });
    expect(JSON.stringify(answer)).not.toContain(draft.password);
    expect(JSON.stringify(answer)).not.toContain('password');
  });

  it('lists an entry it cannot decrypt without its content, so it can still be replaced or deleted', async () => {
    await givenUnlocked();
    const instagram = await givenEntry('instagram', LOGIN_URL);
    const discord = await givenEntry('discord', 'https://discord.com/login');
    for (const entry of server.entries) entry.serviceKey = entry.id === instagram ? 'discord' : 'instagram';
    expect((await service.listEntries()).entries).toEqual([
      { id: instagram, serviceKey: 'discord', loginUrl: null, loginOrigin: null, username: null, siteOrigins: null },
      { id: discord, serviceKey: 'instagram', loginUrl: null, loginOrigin: null, username: null, siteOrigins: null },
    ]);
  });

  it('lists a stored entry whose bytes had no valid length as unreadable, and lets it be replaced', async () => {
    await givenUnlocked();
    const id = crypto.randomUUID();
    server.entries.push({ id, serviceKey: 'instagram', version: 2, encrypted: null });
    server.entries.push({ id: crypto.randomUUID(), serviceKey: 'discord', version: 0, encrypted: null });
    expect((await service.listEntries()).entries).toEqual([
      { id, serviceKey: 'instagram', loginUrl: null, loginOrigin: null, username: null, siteOrigins: null },
    ]);
    expect(await service.saveEntry({ ...draft, password: '' })).toEqual({ ok: false, error: 'invalid-entry' });
    expect(await service.saveEntry(draft)).toEqual({ ok: true });
    expect(server.calls.at(-1)).toBe(`storeEntry:${id}:3`);
  });

  it('refuses to save while the server holds two entries for the service, and says so', async () => {
    await givenUnlocked();
    const first = await givenEntry('instagram', LOGIN_URL);
    const second = await givenEntry('instagram', 'https://www.instagram.com/other/');
    expect(await service.saveEntry(draft)).toEqual({ ok: false, error: 'duplicate-entry' });
    expect(server.count('storeEntry')).toBe(0);
    expect(server.count('reserveEntry')).toBe(0);
    expect((await service.listEntries()).entries?.map((entry) => entry.id)).toEqual([first, second]);
    const lookup = await service.lookupByService('instagram');
    expect(lookup.status === 'found' ? lookup.entryId : null).toBe(first);
    expect(await service.deleteEntry(second)).toEqual({ ok: true });
    expect(await service.saveEntry(draft)).toEqual({ ok: true });
  });

  it('answers locked for every entry command while locked, without a request', async () => {
    await givenPaired();
    givenInitialized();
    expect(await service.listEntries()).toEqual({ ok: false, error: 'locked' });
    expect(await service.saveEntry(draft)).toEqual({ ok: false, error: 'locked' });
    expect(await service.loadSecret(crypto.randomUUID())).toBeNull();
    expect(await service.findEntryByOrigin('https://www.instagram.com')).toBeNull();
    expect(server.calls).toEqual([]);
  });

  it('answers not-paired without a pairing and pairing-invalid after a refused token', async () => {
    expect(await service.listEntries()).toEqual({ ok: false, error: 'not-paired' });
    expect(await service.unlock(PASSWORD)).toEqual({ ok: false, error: 'not-paired' });
    await givenUnlocked();
    server.failNext = new VaultApiError('unauthorized');
    expect(await service.listEntries()).toEqual({ ok: false, error: 'pairing-invalid' });
    expect((await loadPairing(fake.api))?.invalid).toBe(true);
    expect(await service.listEntries()).toEqual({ ok: false, error: 'pairing-invalid' });
    expect(server.count('getVault')).toBe(1);
  });
});

describe('vault service: a key that ends while the server answers', () => {
  const OTHER_KEY = 'b3RoZXIga2V5IG90aGVyIGtleSBvdGhlciBrZXkgb3Q=';

  it.each([
    ['locked', async (): Promise<void> => lock.lock()],
    ['unlocked again with another key', async (): Promise<void> => lock.unlock({ vaultId: VAULT_ID, keyVersion: 1, rawKeyB64: OTHER_KEY })],
  ])('lists nothing when the vault was %s during the request', async (_name, change) => {
    await givenUnlocked();
    await givenEntry('instagram', LOGIN_URL);
    server.afterCall = async (call) => (call === 'getVault' ? change() : undefined);
    expect(await service.listEntries()).toEqual({ ok: false, error: 'locked' });
  });

  it('gives no secret when the vault was locked during the request', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    server.afterCall = async (call) => (call === 'getVault' ? lock.lock() : undefined);
    expect(await service.lookupSecret(id)).toEqual({ status: 'locked' });
    expect(await service.lookupByService('instagram')).toEqual({ status: 'locked' });
    expect(await service.findEntryByOrigin(LOGIN_ORIGIN)).toBeNull();
  });

  it('stores nothing when the vault was locked while the entry id was reserved', async () => {
    await givenUnlocked();
    server.afterCall = async (call) => (call === 'reserveEntry' ? lock.lock() : undefined);
    expect(await service.saveEntry(draft)).toEqual({ ok: false, error: 'locked' });
    expect(server.count('storeEntry')).toBe(0);
  });

  it('lists nothing when the vault was locked while the entries were decrypted', async () => {
    await givenUnlocked();
    await givenEntry('instagram', LOGIN_URL);
    const current = lock.current.bind(lock);
    let reads = 0;
    vi.spyOn(lock, 'current').mockImplementation(async () => {
      reads += 1;
      if (reads === 3) await lock.lock();
      return current();
    });
    expect(await service.listEntries()).toEqual({ ok: false, error: 'locked' });
  });
});

describe('vault service: secrets for a fill', () => {
  it('decrypts one entry by id, and gives nothing for an unknown id or a reserved entry', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    const reserved = crypto.randomUUID();
    server.entries.push({ id: reserved, serviceKey: 'discord', version: 0, encrypted: null });
    expect(await service.loadSecret(id)).toEqual({ loginUrl: LOGIN_URL, username: draft.username, password: draft.password, siteOrigins: [LOGIN_ORIGIN] });
    expect(await service.loadSecret(reserved)).toBeNull();
    expect(await service.loadSecret(crypto.randomUUID())).toBeNull();
    expect(await service.loadSecret('not-a-guid')).toBeNull();
  });

  it('gives the password of one login for the edit form, and only fixed words when locked or unreadable', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    const reserved = crypto.randomUUID();
    server.entries.push({ id: reserved, serviceKey: 'discord', version: 0, encrypted: null });
    expect(await service.entryPassword(id)).toEqual({ ok: true, password: draft.password });
    expect(await service.entryPassword(reserved)).toEqual({ ok: false, error: 'failed' });
    expect(await service.entryPassword('not-a-guid')).toEqual({ ok: false, error: 'failed' });
    await lock.lock();
    expect(await service.entryPassword(id)).toEqual({ ok: false, error: 'locked' });
  });

  it('gives nothing when the server swapped the service keys of two entries', async () => {
    await givenUnlocked();
    const instagram = await givenEntry('instagram', LOGIN_URL);
    const discord = await givenEntry('discord', 'https://discord.com/login');
    for (const entry of server.entries) entry.serviceKey = entry.id === instagram ? 'discord' : 'instagram';
    expect(await service.loadSecret(instagram)).toBeNull();
    expect(await service.loadSecret(discord)).toBeNull();
  });

  it('gives nothing when the server answers with the ciphertext of another entry', async () => {
    await givenUnlocked();
    const instagram = await givenEntry('instagram', LOGIN_URL);
    const discord = await givenEntry('discord', 'https://discord.com/login');
    const [first, second] = server.entries;
    if (first !== undefined && second !== undefined) first.encrypted = second.encrypted;
    expect(await service.loadSecret(instagram)).toBeNull();
    expect((await service.loadSecret(discord))?.loginUrl).toBe('https://discord.com/login');
  });

  it('finds the entry of a service with its id, and tells locked, missing and unreadable apart from found', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    server.entries.push({ id: crypto.randomUUID(), serviceKey: 'discord', version: 0, encrypted: null });
    expect(await service.lookupByService('instagram')).toEqual({
      status: 'found',
      entryId: id,
      secret: { loginUrl: LOGIN_URL, username: draft.username, password: draft.password, siteOrigins: [LOGIN_ORIGIN] },
    });
    expect(await service.lookupByService('discord')).toEqual({ status: 'refused' });
    expect(await service.lookupByService('github')).toEqual({ status: 'refused' });
    expect(await service.lookupByService('telegram')).toEqual({ status: 'refused' });
    await lock.lock();
    const before = server.calls.length;
    expect(await service.lookupByService('instagram')).toEqual({ status: 'locked' });
    expect(server.calls.length).toBe(before);
  });

  it('tells whether a stored entry exists for a service without the vault key, for the locked sign', async () => {
    await givenPaired();
    givenInitialized();
    await givenEntry('instagram', LOGIN_URL);
    server.entries.push({ id: crypto.randomUUID(), serviceKey: 'discord', version: 0, encrypted: null });
    expect(await service.hasEntryFor('instagram')).toBe(true);
    expect(await service.hasEntryFor('discord')).toBe(false);
    expect(await service.hasEntryFor('github')).toBe(false);
    server.failNext = new VaultApiError('network');
    expect(await service.hasEntryFor('instagram')).toBe(false);
    await fake.storage.local.clear();
    expect(await service.hasEntryFor('instagram')).toBe(false);
  });

  it('finds the entry whose login address has exactly the given origin', async () => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    await givenEntry('discord', 'https://discord.com/login');
    expect(await service.findEntryByOrigin('https://www.instagram.com')).toBe(id);
    expect(await service.findEntryByOrigin('https://instagram.com')).toBeNull();
    expect(await service.findEntryByOrigin('https://evil.example')).toBeNull();
  });

  it('writes to the console why no entry was found: the readable login origins, or the refusal of the vault, never a secret', async () => {
    const info = vi.spyOn(console, 'info').mockImplementation(() => undefined);
    await givenUnlocked();
    await givenEntry('instagram', LOGIN_URL);
    server.entries.push({ id: crypto.randomUUID(), serviceKey: 'discord', version: 0, encrypted: null });
    expect(await service.findEntryByOrigin('https://github.com')).toBeNull();
    server.failNext = new VaultApiError('network');
    expect(await service.findEntryByOrigin('https://github.com')).toBeNull();
    const logged = info.mock.calls.map((call) => call.join(' '));
    expect(logged[0]).toContain('no-entry https://github.com entries 2, readable 1, login origins https://www.instagram.com');
    expect(logged[1]).toContain('vault-not-open https://github.com network');
    for (const line of logged) for (const secret of [PASSWORD, draft.username, draft.password, pairing.token]) expect(line).not.toContain(secret);
    info.mockRestore();
  });
});

describe('vault service: a session that no longer matches the server', () => {
  it.each([
    ['the vault was deleted and created again', (): void => void (server.vaultId = crypto.randomUUID())],
    ['the password was changed in another browser', (): void => void (server.keyVersion = 2)],
  ])('10. locks and uploads nothing when %s', async (_name, change) => {
    await givenUnlocked();
    const id = await givenEntry('instagram', LOGIN_URL);
    change();
    const deriveKey = vi.spyOn(crypto.subtle, 'deriveKey');
    const encrypt = vi.spyOn(crypto.subtle, 'encrypt');
    expect(await service.saveEntry(draft)).toEqual({ ok: false, error: 'needs-unlock' });
    expect(await lock.current()).toBeNull();
    await lock.unlock({ vaultId: VAULT_ID, keyVersion: 1, rawKeyB64: toBase64(prepared.rawKey) });
    expect(await service.changePassword(PASSWORD, NEW_PASSWORD)).toEqual({ ok: false, error: 'needs-unlock' });
    expect(await lock.current()).toBeNull();
    await lock.unlock({ vaultId: VAULT_ID, keyVersion: 1, rawKeyB64: toBase64(prepared.rawKey) });
    expect(await service.loadSecret(id)).toBeNull();
    expect(await lock.current()).toBeNull();
    await lock.unlock({ vaultId: VAULT_ID, keyVersion: 1, rawKeyB64: toBase64(prepared.rawKey) });
    expect(await service.listEntries()).toEqual({ ok: false, error: 'needs-unlock' });
    expect(server.calls.filter((call) => !call.startsWith('getVault'))).toEqual([]);
    expect(deriveKey).not.toHaveBeenCalled();
    expect(encrypt).not.toHaveBeenCalled();
  });
});
