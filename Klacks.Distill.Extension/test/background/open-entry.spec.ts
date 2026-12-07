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
import { KDF_MIN_ITERATIONS, OPEN_DECISION_MAX_MS } from '../../src/shared/limits.js';
import { FakeChrome, settle } from '../fakes/fake-chrome.js';
import { FakeVaultServer } from '../fakes/fake-vault-api.js';

const START = 1_800_000_000_000;
const PASSWORD = 'correct horse battery staple';
const VAULT_ID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const DISTILL_TAB = 7;
const NEW_TAB = 100;
const LOGIN_ORIGIN = 'https://www.instagram.com';
const HELP_ORIGIN = 'https://help.instagram.com';
const LOGIN_PATH = '/accounts/login/';
const LOGIN_URL = `${LOGIN_ORIGIN}${LOGIN_PATH}`;
const LOGIN_PATTERN = 'https://www.instagram.com/*';
const NOTE_URL = `${LOGIN_ORIGIN}/p/abc/?utm=mail#comments`;
const SITES = [LOGIN_ORIGIN, HELP_ORIGIN];
const ENTRY_PASSWORD = 'S3cret!-pass';
const pairing: Pairing = { distillOrigin: 'http://127.0.0.1:5080', deviceId: '7c9e6679-7425-40de-944b-e07fc1f90ae7', token: 'distill_vault_0123456789abcdef', invalid: false };

let prepared: CreatedVault;
let fake: FakeChrome;
let server: FakeVaultServer;
let lock: LockController;
let vault: VaultService;
let fills: FillCoordinator;
let time: number;

beforeAll(async () => {
  prepared = await createVault(PASSWORD, VAULT_ID, KDF_MIN_ITERATIONS);
});

beforeEach(async () => {
  fake = new FakeChrome();
  server = new FakeVaultServer();
  server.vaultId = VAULT_ID;
  server.wrapped = structuredClone(prepared.wrapped);
  server.keyVersion = 1;
  time = START;
  lock = new LockController(fake.api);
  vault = new VaultService(fake.api, lock, new UnlockBackoff(fake.api, () => START), server.connect, KDF_MIN_ITERATIONS, () => START);
  fills = new FillCoordinator(fake.api, lock, (entryId) => vault.loadSecret(entryId), () => START);
  await savePairing(fake.api, pairing);
  await lock.unlock({ vaultId: VAULT_ID, keyVersion: 1, rawKeyB64: toBase64(prepared.rawKey) });
  fake.action.texts.length = 0;
  fake.permissions.granted.add(LOGIN_PATTERN);
});

async function givenEntry(serviceKey: string, loginUrl: string, siteOrigins: string[] = [new URL(loginUrl).origin]): Promise<string> {
  const id = crypto.randomUUID();
  const secret = { loginUrl, username: 'owner@example.ch', password: ENTRY_PASSWORD, siteOrigins };
  const encrypted = await encryptEntry(prepared.rawKey, { vaultId: VAULT_ID, entryId: id, version: 1, serviceKey }, secret);
  server.entries.push({ id, serviceKey, version: 1, encrypted });
  return id;
}

function open(serviceKey: string, url: string): Promise<boolean> {
  return openEntry(fake.api, vault, fills, serviceKey, url, DISTILL_TAB, () => time);
}

async function expectLeftToThePage(handled: boolean): Promise<void> {
  await settle();
  expect(handled).toBe(false);
  expect(fake.tabs.created).toEqual([]);
  expect(fake.storage.session.dump()['pendingFill']).toBeUndefined();
  expect(fake.scripting.executed).toEqual([]);
}

describe('open a note link from Distill', () => {
  it('1. opens the proposed address itself when it is on a site of the entry, and waits to fill that tab', async () => {
    const id = await givenEntry('instagram', LOGIN_URL, SITES);
    expect(await open('instagram', NOTE_URL)).toBe(true);
    expect(fake.tabs.created).toEqual([{ url: NOTE_URL, openerTabId: DISTILL_TAB, active: true }]);
    expect(fake.storage.session.dump()['pendingFill']).toEqual({
      tabId: NEW_TAB,
      entryId: id,
      loginOrigin: LOGIN_ORIGIN,
      loginPath: LOGIN_PATH,
      allowedOrigins: SITES,
      deadline: START + 60_000,
      stage: 'full',
    });
    expect(fake.action.texts).toEqual([]);
    expect(fake.storage.session.json()).not.toContain(ENTRY_PASSWORD);
    expect(fake.storage.session.json()).not.toContain('owner@example.ch');
    expect(fake.scripting.executed).toEqual([]);
  });

  it('1. opens an address on another site of the entry, in the form the check has seen', async () => {
    await givenEntry('instagram', LOGIN_URL, SITES);
    expect(await open('instagram', 'https://HELP.instagram.com:443')).toBe(true);
    expect(fake.tabs.created).toEqual([{ url: 'https://help.instagram.com/', openerTabId: DISTILL_TAB, active: true }]);
  });

  it.each([
    'https://evil.example/',
    'https://instagram.com/p/abc/',
    'https://about.instagram.com/',
    'http://www.instagram.com/p/abc/',
    'https://www.instagram.com.evil.example/',
    'https://www.instagram.com:444/',
    'https://user:pw@www.instagram.com/',
    'https://www.instagram.com@evil.example/',
    'javascript:alert(1)',
    'chrome://settings/',
    'not an address',
    '',
  ])('2. leaves %s to the page: outside the sites of the entry, nothing is opened and no sign is shown', async (url) => {
    await givenEntry('instagram', LOGIN_URL, SITES);
    await expectLeftToThePage(await open('instagram', url));
    expect(fake.action.texts).toEqual([]);
  });

  it('2. cannot even store a site as a pattern', async () => {
    await expect(givenEntry('instagram', LOGIN_URL, [LOGIN_ORIGIN, 'https://*.instagram.com'])).rejects.toMatchObject({ code: 'entry-invalid' });
  });

  it('answers at once while an earlier tab is still being looked at, and still starts the fill of the new tab', async () => {
    await givenEntry('instagram', LOGIN_URL, SITES);
    expect(await open('instagram', LOGIN_URL)).toBe(true);
    await settle();
    let finishLook: (value: { frameId: number; result: unknown }[]) => void = () => undefined;
    fake.scripting.executeScript = () => new Promise((resolve) => (finishLook = resolve));
    void fills.onNavigation('dom-ready', { tabId: NEW_TAB, frameId: 0, url: LOGIN_URL, documentId: 'DOC1' });
    await settle();
    expect(fake.storage.session.dump()['pendingFill']).toBeUndefined();
    const answer = await Promise.race([open('instagram', NOTE_URL), settle().then(() => 'still waiting')]);
    expect(answer).toBe(true);
    finishLook([{ frameId: 0, result: 'no-form' }]);
    await settle();
    expect((fake.storage.session.dump()['pendingFill'] as { tabId: number }).tabId).toBe(NEW_TAB + 1);
  });

  it('3. leaves the link to the page when there is no entry for the service', async () => {
    await givenEntry('discord', 'https://discord.com/login');
    server.entries.push({ id: crypto.randomUUID(), serviceKey: 'github', version: 0, encrypted: null });
    await expectLeftToThePage(await open('instagram', NOTE_URL));
    await expectLeftToThePage(await open('github', 'https://github.com/'));
    await expectLeftToThePage(await open('telegram', NOTE_URL));
    expect(fake.action.texts).toEqual([]);
  });

  it('3. never uses the entry of another service for the proposed address', async () => {
    await givenEntry('discord', 'https://discord.com/login');
    await expectLeftToThePage(await open('discord', NOTE_URL));
  });

  it('4. leaves the link to the page when the server swapped the service keys of two entries', async () => {
    const instagram = await givenEntry('instagram', LOGIN_URL);
    await givenEntry('discord', 'https://discord.com/login');
    for (const entry of server.entries) entry.serviceKey = entry.id === instagram ? 'discord' : 'instagram';
    await expectLeftToThePage(await open('instagram', NOTE_URL));
    await expectLeftToThePage(await open('discord', NOTE_URL));
    expect(fake.action.texts).toEqual([]);
  });

  it('5. while locked leaves the link to the page at once and shows the locked sign', async () => {
    await givenEntry('instagram', LOGIN_URL);
    await lock.lock();
    let release: () => void = () => undefined;
    server.holdVault = new Promise((resolve) => (release = resolve));
    const handled = await open('instagram', NOTE_URL);
    await expectLeftToThePage(handled);
    expect(fake.action.textOf()).toBe('');
    release();
    await settle();
    expect(server.calls).toEqual(['getVault']);
    expect(fake.action.textOf()).toBe('!');
    expect(fake.action.titleOf()).toBe('badgeLocked');
  });

  it('5. while locked shows no sign for a service without an entry', async () => {
    await givenEntry('discord', 'https://discord.com/login');
    await lock.lock();
    const signsBefore = fake.action.texts.length;
    await expectLeftToThePage(await open('instagram', NOTE_URL));
    expect(fake.action.texts.length).toBe(signsBefore);
  });

  it('5. while locked asks nobody about an address that is not HTTPS', async () => {
    await givenEntry('instagram', LOGIN_URL);
    await lock.lock();
    await expectLeftToThePage(await open('instagram', 'http://www.instagram.com/p/abc/'));
    expect(server.calls).toEqual([]);
  });

  it('6. leaves the link to the page without the host permission for exactly the login host', async () => {
    await givenEntry('instagram', LOGIN_URL, SITES);
    fake.permissions.granted.clear();
    fake.permissions.granted.add('https://instagram.com/*');
    fake.permissions.granted.add('https://help.instagram.com/*');
    await expectLeftToThePage(await open('instagram', `${HELP_ORIGIN}/article/1`));
    expect(fake.action.textOf(DISTILL_TAB)).toBe('!');
    expect(fake.action.titleOf(DISTILL_TAB)).toBe('badgeMissingPermission');
    expect(fake.permissions.requested).toEqual([]);
  });

  it('7. marks the pairing as refused when the server no longer accepts the token', async () => {
    await givenEntry('instagram', LOGIN_URL);
    server.failNext = new VaultApiError('unauthorized');
    await expectLeftToThePage(await open('instagram', NOTE_URL));
    expect((await loadPairing(fake.api))?.invalid).toBe(true);
  });

  it.each([
    ['the vault was deleted and created again', (): void => void (server.vaultId = crypto.randomUUID())],
    ['the password was changed in another browser', (): void => void (server.keyVersion = 2)],
  ])('8. locks and leaves the link to the page when %s', async (_name, change) => {
    await givenEntry('instagram', LOGIN_URL);
    change();
    await expectLeftToThePage(await open('instagram', NOTE_URL));
    expect(await lock.current()).toBeNull();
    expect(fake.action.textOf()).toBe('!');
  });

  it('9. leaves the link to the page when the server is not reachable', async () => {
    await givenEntry('instagram', LOGIN_URL);
    server.failNext = new VaultApiError('network');
    await expectLeftToThePage(await open('instagram', NOTE_URL));
    expect(fake.action.texts).toEqual([]);
    expect(await lock.current()).not.toBeNull();
  });

  it('10. leaves the link to the page when the tab cannot be opened', async () => {
    await givenEntry('instagram', LOGIN_URL);
    fake.tabs.createError = new Error('No current window');
    await expectLeftToThePage(await open('instagram', NOTE_URL));
  });

  it('11. opens nothing itself once the decision took longer than the page waits for', async () => {
    await givenEntry('instagram', LOGIN_URL);
    let asked = 0;
    const slow = (): number => (asked++ === 0 ? START : START + OPEN_DECISION_MAX_MS + 1);
    const handled = await openEntry(fake.api, vault, fills, 'instagram', NOTE_URL, DISTILL_TAB, slow);
    await expectLeftToThePage(handled);
    asked = 0;
    const inTime = (): number => (asked++ === 0 ? START : START + OPEN_DECISION_MAX_MS);
    expect(await openEntry(fake.api, vault, fills, 'instagram', NOTE_URL, DISTILL_TAB, inTime)).toBe(true);
  });

  it('12. fills the opened tab once the login page of the service appears, not the opened page itself and no other tab', async () => {
    await givenEntry('instagram', LOGIN_URL, SITES);
    fills.listen();
    expect(await open('instagram', NOTE_URL)).toBe(true);
    fake.scripting.results.push('filled', 'filled');
    await fills.onNavigation('dom-ready', { tabId: DISTILL_TAB, frameId: 0, url: LOGIN_URL, documentId: 'OTHER' });
    expect(fake.scripting.executed).toEqual([]);
    await fills.onNavigation('dom-ready', { tabId: NEW_TAB, frameId: 0, url: NOTE_URL, documentId: 'DOC1' });
    expect(fake.scripting.executed).toEqual([]);
    await fills.onNavigation('committed', { tabId: NEW_TAB, frameId: 0, url: `${LOGIN_URL}?next=%2Fp%2Fabc%2F`, documentId: 'DOC2' });
    await fills.onNavigation('dom-ready', { tabId: NEW_TAB, frameId: 0, url: `${LOGIN_URL}?next=%2Fp%2Fabc%2F`, documentId: 'DOC2' });
    expect(fake.scripting.executed.map((injection) => injection.target)).toEqual([
      { tabId: NEW_TAB, documentIds: ['DOC2'] },
      { tabId: NEW_TAB, documentIds: ['DOC2'] },
    ]);
    expect((fake.scripting.executed[1]?.args?.[0] as { password: string }).password).toBe(ENTRY_PASSWORD);
    expect(fake.scripting.executed.filter((injection) => JSON.stringify(injection.args).includes(ENTRY_PASSWORD)).length).toBe(1);
  });
});
