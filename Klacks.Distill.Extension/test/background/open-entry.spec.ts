// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { beforeAll, beforeEach, describe, expect, it } from 'vitest';
import { VaultApiError } from '../../src/api/vault-api-error.js';
import { FillCoordinator } from '../../src/background/fill-coordinator.js';
import { LockController } from '../../src/background/lock-controller.js';
import { openEntry } from '../../src/background/open-entry.js';
import type { Pairing } from '../../src/background/pairing.interface.js';
import { loadPairing, savePairing } from '../../src/background/session-store.js';
import { UnlockBackoff } from '../../src/background/unlock-backoff.js';
import { VaultService } from '../../src/background/vault-service.js';
import { toBase64 } from '../../src/crypto/base64.js';
import type { CreatedVault } from '../../src/crypto/created-vault.interface.js';
import { createVault, encryptEntry } from '../../src/crypto/vault-crypto.js';
import { KDF_MIN_ITERATIONS } from '../../src/shared/limits.js';
import { FakeChrome } from '../fakes/fake-chrome.js';
import { FakeVaultServer } from '../fakes/fake-vault-api.js';

const START = 1_800_000_000_000;
const PASSWORD = 'correct horse battery staple';
const VAULT_ID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const DISTILL_TAB = 7;
const NEW_TAB = 100;
const LOGIN_URL = 'https://www.instagram.com/accounts/login/';
const LOGIN_ORIGIN = 'https://www.instagram.com';
const LOGIN_PATTERN = 'https://www.instagram.com/*';
const ENTRY_PASSWORD = 'S3cret!-pass';
const pairing: Pairing = { distillOrigin: 'http://127.0.0.1:5080', deviceId: '7c9e6679-7425-40de-944b-e07fc1f90ae7', token: 'distill_vault_0123456789abcdef', invalid: false };

let prepared: CreatedVault;
let fake: FakeChrome;
let server: FakeVaultServer;
let lock: LockController;
let vault: VaultService;
let fills: FillCoordinator;

beforeAll(async () => {
  prepared = await createVault(PASSWORD, VAULT_ID, KDF_MIN_ITERATIONS);
});

beforeEach(async () => {
  fake = new FakeChrome();
  server = new FakeVaultServer();
  server.vaultId = VAULT_ID;
  server.wrapped = structuredClone(prepared.wrapped);
  server.keyVersion = 1;
  lock = new LockController(fake.api);
  vault = new VaultService(fake.api, lock, new UnlockBackoff(fake.api, () => START), server.connect, KDF_MIN_ITERATIONS, () => START);
  fills = new FillCoordinator(fake.api, lock, (entryId) => vault.loadSecret(entryId), () => START);
  await savePairing(fake.api, pairing);
  await lock.unlock({ vaultId: VAULT_ID, keyVersion: 1, rawKeyB64: toBase64(prepared.rawKey) });
  fake.permissions.granted.add(LOGIN_PATTERN);
});

async function givenEntry(serviceKey: string, loginUrl: string): Promise<string> {
  const id = crypto.randomUUID();
  const secret = { loginUrl, username: 'owner@example.ch', password: ENTRY_PASSWORD };
  const encrypted = await encryptEntry(prepared.rawKey, { vaultId: VAULT_ID, entryId: id, version: 1, serviceKey }, secret);
  server.entries.push({ id, serviceKey, version: 1, encrypted });
  return id;
}

function open(entryId: string): Promise<void> {
  return openEntry(fake.api, vault, fills, entryId, DISTILL_TAB);
}

function expectNoTab(): void {
  expect(fake.tabs.created).toEqual([]);
  expect(fake.storage.session.dump()['pendingFill']).toBeUndefined();
  expect(fake.scripting.executed).toEqual([]);
}

describe('open an entry from Distill', () => {
  it('1. opens the login address of the decrypted entry next to Distill and waits to fill that tab', async () => {
    const id = await givenEntry('instagram', LOGIN_URL);
    await open(id);
    expect(fake.tabs.created).toEqual([{ url: LOGIN_URL, openerTabId: DISTILL_TAB, active: true }]);
    expect(fake.storage.session.dump()['pendingFill']).toEqual({
      tabId: NEW_TAB,
      entryId: id,
      expectedOrigin: LOGIN_ORIGIN,
      deadline: START + 60_000,
      stage: 'full',
    });
    expect(fake.action.textOf(DISTILL_TAB)).toBe('');
    expect(fake.storage.session.json()).not.toContain(ENTRY_PASSWORD);
    expect(fake.storage.session.json()).not.toContain('owner@example.ch');
    expect(fake.scripting.executed).toEqual([]);
  });

  it('2. opens nothing while locked and shows the locked sign on the Distill tab', async () => {
    const id = await givenEntry('instagram', LOGIN_URL);
    await lock.lock();
    await open(id);
    expectNoTab();
    expect(server.calls).toEqual([]);
    expect(fake.action.textOf(DISTILL_TAB)).toBe('!');
    expect(fake.action.titleOf(DISTILL_TAB)).toBe('badgeLocked');
  });

  it('3. opens nothing for an id the server does not know', async () => {
    await givenEntry('instagram', LOGIN_URL);
    await open(crypto.randomUUID());
    expectNoTab();
    expect(fake.action.textOf(DISTILL_TAB)).toBe('×');
  });

  it('3. opens nothing for a value that is not an id, without asking the server', async () => {
    await open('../x');
    expectNoTab();
    expect(server.calls).toEqual([]);
    expect(fake.action.textOf(DISTILL_TAB)).toBe('×');
  });

  it('3. opens nothing for an entry that was reserved but never stored', async () => {
    const id = crypto.randomUUID();
    server.entries.push({ id, serviceKey: 'instagram', version: 0, encrypted: null });
    await open(id);
    expectNoTab();
    expect(fake.action.textOf(DISTILL_TAB)).toBe('×');
  });

  it('4. opens nothing when the server swapped the service keys of two entries', async () => {
    const instagram = await givenEntry('instagram', LOGIN_URL);
    await givenEntry('discord', 'https://discord.com/login');
    fake.permissions.granted.add('https://discord.com/*');
    for (const entry of server.entries) entry.serviceKey = entry.id === instagram ? 'discord' : 'instagram';
    await open(instagram);
    expectNoTab();
    expect(fake.action.textOf(DISTILL_TAB)).toBe('×');
  });

  it('5. opens nothing without the host permission for exactly the login host', async () => {
    const id = await givenEntry('instagram', LOGIN_URL);
    fake.permissions.granted.clear();
    fake.permissions.granted.add('https://instagram.com/*');
    fake.permissions.granted.add('https://*.instagram.com/*');
    await open(id);
    expectNoTab();
    expect(fake.action.textOf(DISTILL_TAB)).toBe('!');
    expect(fake.action.titleOf(DISTILL_TAB)).toBe('badgeMissingPermission');
    expect(fake.permissions.requested).toEqual([]);
  });

  it('6. marks the pairing as refused when the server no longer accepts the token', async () => {
    const id = await givenEntry('instagram', LOGIN_URL);
    server.failNext = new VaultApiError('unauthorized');
    await open(id);
    expectNoTab();
    expect((await loadPairing(fake.api))?.invalid).toBe(true);
  });

  it.each([
    ['the vault was deleted and created again', (): void => void (server.vaultId = crypto.randomUUID())],
    ['the password was changed in another browser', (): void => void (server.keyVersion = 2)],
  ])('10. locks and opens nothing when %s', async (_name, change) => {
    const id = await givenEntry('instagram', LOGIN_URL);
    change();
    await open(id);
    expectNoTab();
    expect(await lock.current()).toBeNull();
    expect(fake.action.textOf(DISTILL_TAB)).toBe('!');
  });

  it('opens nothing when the server is not reachable', async () => {
    const id = await givenEntry('instagram', LOGIN_URL);
    server.failNext = new VaultApiError('network');
    await open(id);
    expectNoTab();
    expect(fake.action.textOf(DISTILL_TAB)).toBe('×');
    expect(await lock.current()).not.toBeNull();
  });

  it('starts no fill when the tab cannot be opened', async () => {
    const id = await givenEntry('instagram', LOGIN_URL);
    fake.tabs.createError = new Error('No current window');
    await open(id);
    expectNoTab();
    expect(fake.action.textOf(DISTILL_TAB)).toBe('×');
  });

  it('fills the opened tab once the login page is ready, and no other', async () => {
    const id = await givenEntry('instagram', LOGIN_URL);
    fills.listen();
    await open(id);
    fake.scripting.results.push('filled');
    await fills.onNavigation('dom-ready', { tabId: DISTILL_TAB, frameId: 0, url: LOGIN_URL, documentId: 'OTHER' });
    expect(fake.scripting.executed).toEqual([]);
    await fills.onNavigation('dom-ready', { tabId: NEW_TAB, frameId: 0, url: LOGIN_URL, documentId: 'DOC1' });
    expect(fake.scripting.executed.length).toBe(1);
    expect(fake.scripting.executed[0]?.target).toEqual({ tabId: NEW_TAB, documentIds: ['DOC1'] });
    expect((fake.scripting.executed[0]?.args?.[0] as { password: string }).password).toBe(ENTRY_PASSWORD);
  });
});
