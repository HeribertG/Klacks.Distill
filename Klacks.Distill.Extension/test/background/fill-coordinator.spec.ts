// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { beforeEach, describe, expect, it, vi } from 'vitest';
import { FillCoordinator } from '../../src/background/fill-coordinator.js';
import { LockController } from '../../src/background/lock-controller.js';
import type { EntrySecret } from '../../src/crypto/entry-secret.interface.js';
import { fillInPage } from '../../src/fill/fill-in-page.js';
import type { FillRequest } from '../../src/fill/fill-request.interface.js';
import { FakeChrome, settle } from '../fakes/fake-chrome.js';
import type { FakeNavigationDetails } from '../fakes/fake-chrome.js';

const START = 1_800_000_000_000;
const TAB_ID = 100;
const ENTRY_ID = '3f2504e0-4f89-41d3-9a0c-0305e82c3301';
const LOGIN_ORIGIN = 'https://www.instagram.com';
const HELP_ORIGIN = 'https://help.instagram.com';
const LOGIN_PATH = '/accounts/login/';
const LOGIN_URL = `${LOGIN_ORIGIN}${LOGIN_PATH}?next=%2Fp%2Fabc%2F`;
const POST_URL = `${LOGIN_ORIGIN}/p/abc/`;
const SITES = [LOGIN_ORIGIN, HELP_ORIGIN];
const secret: EntrySecret = { loginUrl: `${LOGIN_ORIGIN}${LOGIN_PATH}`, username: 'owner@example.ch', password: 'S3cret!-pass', siteOrigins: SITES };
const ready: FakeNavigationDetails = { tabId: TAB_ID, frameId: 0, url: LOGIN_URL, documentId: 'DOC1' };
const PENDING = { tabId: TAB_ID, entryId: ENTRY_ID, loginOrigin: LOGIN_ORIGIN, loginPath: LOGIN_PATH, allowedOrigins: SITES, deadline: START + 60_000, stage: 'full' };
const DRY_RUN: FillRequest = { expectedOrigin: LOGIN_ORIGIN, username: '', password: '', mode: 'full', onlyOnPath: LOGIN_PATH, dryRun: true, waitMs: 8_000, pollMs: 250 };
const REAL_FILL: FillRequest = { ...DRY_RUN, username: secret.username, password: secret.password, dryRun: false };

let fake: FakeChrome;
let lock: LockController;
let time: number;
let loadSecret: ReturnType<typeof vi.fn<(entryId: string) => Promise<EntrySecret | null>>>;
let fills: FillCoordinator;

beforeEach(async () => {
  fake = new FakeChrome();
  time = START;
  lock = new LockController(fake.api);
  await lock.unlock({ vaultId: '0f8fad5b-d9cb-469f-a165-70867728950e', keyVersion: 1, rawKeyB64: 'a2V5' });
  fake.action.texts.length = 0;
  loadSecret = vi.fn(async () => secret);
  fills = new FillCoordinator(fake.api, lock, loadSecret, () => time);
  fills.listen();
});

function pendingInStorage(): unknown {
  return fake.storage.session.dump()['pendingFill'];
}

function start(): Promise<void> {
  return fills.startPending(TAB_ID, ENTRY_ID, secret.loginUrl, SITES);
}

function requestOf(index: number): FillRequest | undefined {
  return fake.scripting.executed[index]?.args?.[0] as FillRequest | undefined;
}

function injectionsWithSecret(): number {
  return fake.scripting.executed.filter((injection) => JSON.stringify(injection.args).includes(secret.password)).length;
}

describe('fill coordinator: a tab opened from Distill', () => {
  it('1. stores the pending fill without any secret', async () => {
    await start();
    expect(pendingInStorage()).toEqual(PENDING);
    const stored = `${fake.storage.session.json()}${fake.storage.local.json()}`;
    expect(stored).not.toContain('username');
    expect(stored).not.toContain('password');
    expect(stored).not.toContain(secret.password);
    expect(loadSecret).not.toHaveBeenCalled();
  });

  it('1. stores nothing for a login address that is not HTTPS or a site set without the login origin', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, 'http://www.instagram.com/accounts/login/', SITES);
    await fills.startPending(TAB_ID, ENTRY_ID, secret.loginUrl, [HELP_ORIGIN]);
    expect(pendingInStorage()).toBeUndefined();
  });

  it('2. drops the fill silently when the top frame leaves the sites of the service, and never injects', async () => {
    await start();
    fake.webNavigation.emitCommitted({ ...ready, url: 'https://evil.example/login' });
    await settle();
    expect(pendingInStorage()).toBeUndefined();
    fake.webNavigation.emitDomReady({ ...ready, url: 'https://evil.example/login' });
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(loadSecret).not.toHaveBeenCalled();
    expect(fake.action.texts).toEqual([]);
  });

  it('2. keeps waiting on another site of the service and injects nothing there', async () => {
    await start();
    fake.webNavigation.emitCommitted({ ...ready, url: `${HELP_ORIGIN}/article/1` });
    fake.webNavigation.emitDomReady({ ...ready, url: `${HELP_ORIGIN}/article/1` });
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(pendingInStorage()).toEqual(PENDING);
  });

  it('3. looks for a login form without any secret first, then fills that same document once', async () => {
    await start();
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitCommitted(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed.length).toBe(2);
    for (const injection of fake.scripting.executed) {
      expect(injection.target).toEqual({ tabId: TAB_ID, documentIds: ['DOC1'] });
      expect(injection.func).toBe(fillInPage);
      expect(Object.keys(injection).sort()).toEqual(['args', 'func', 'target']);
    }
    expect(fake.scripting.executed[0]?.args).toEqual([DRY_RUN]);
    expect(fake.scripting.executed[1]?.args).toEqual([REAL_FILL]);
    expect(loadSecret).toHaveBeenCalledExactlyOnceWith(ENTRY_ID);
    expect(fake.action.textOf(TAB_ID)).toBe('✓');
    expect(pendingInStorage()).toBeUndefined();
    expect(fake.storage.session.json()).not.toContain(secret.password);
  });

  it('3. on another page of the login origin injects nothing at all, shows nothing and keeps waiting', async () => {
    await start();
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitCommitted({ ...ready, url: POST_URL });
    fake.webNavigation.emitDomReady({ ...ready, url: POST_URL });
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(loadSecret).not.toHaveBeenCalled();
    expect(fake.action.texts).toEqual([]);
    expect(pendingInStorage()).toEqual(PENDING);
  });

  it('3. on the login page without a login form injects no secret, shows nothing and keeps waiting', async () => {
    await start();
    fake.scripting.results.push('no-form');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
    expect(requestOf(0)).toEqual(DRY_RUN);
    expect(injectionsWithSecret()).toBe(0);
    expect(loadSecret).not.toHaveBeenCalled();
    expect(fake.action.texts).toEqual([]);
    expect(pendingInStorage()).toEqual(PENDING);
  });

  it('3. fills the login page that appears after a page without a form, and the secret enters one document only', async () => {
    await start();
    fake.scripting.results.push('no-form', 'filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    time = START + 20_000;
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC2' });
    await settle();
    expect(fake.scripting.executed.map((injection) => injection.target)).toEqual([
      { tabId: TAB_ID, documentIds: ['DOC1'] },
      { tabId: TAB_ID, documentIds: ['DOC2'] },
      { tabId: TAB_ID, documentIds: ['DOC2'] },
    ]);
    expect(injectionsWithSecret()).toBe(1);
    expect(fake.action.textOf(TAB_ID)).toBe('✓');
    expect(pendingInStorage()).toBeUndefined();
  });

  it('4. is one-shot: after the fill the service\'s own redirect back gets nothing', async () => {
    await start();
    fake.scripting.results.push('filled', 'filled', 'filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    fake.webNavigation.emitCommitted({ ...ready, url: POST_URL, documentId: 'DOC2' });
    fake.webNavigation.emitDomReady({ ...ready, url: POST_URL, documentId: 'DOC2' });
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC3' });
    await settle();
    expect(fake.scripting.executed.length).toBe(2);
    expect(injectionsWithSecret()).toBe(1);
  });

  it('4b. is one-shot even when two ready events arrive at the same moment', async () => {
    await start();
    fake.scripting.results.push('filled', 'filled', 'filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC2' });
    await settle();
    expect(fake.scripting.executed.length).toBe(2);
    expect(injectionsWithSecret()).toBe(1);
  });

  it('5. after a username-only step fills the password once on the login origin, then nothing more', async () => {
    await start();
    fake.scripting.results.push('username-only', 'username-only', 'filled', 'filled', 'filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(pendingInStorage()).toEqual({ ...PENDING, stage: 'password-only' });
    expect(fake.action.textOf(TAB_ID)).toBe('✓');
    time = START + 30_000;
    fake.webNavigation.emitDomReady({ ...ready, url: `${LOGIN_ORIGIN}/challenge/password/`, documentId: 'DOC2' });
    await settle();
    expect(fake.scripting.executed.length).toBe(4);
    expect(fake.scripting.executed[3]?.target).toEqual({ tabId: TAB_ID, documentIds: ['DOC2'] });
    expect(requestOf(2)).toEqual({ ...DRY_RUN, mode: 'password-only', onlyOnPath: null });
    expect(requestOf(3)).toEqual({ ...REAL_FILL, mode: 'password-only', onlyOnPath: null });
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC3' });
    await settle();
    expect(fake.scripting.executed.length).toBe(4);
  });

  it('5b. drops the password step when the login leaves the sites of the service in between', async () => {
    await start();
    fake.scripting.results.push('username-only', 'username-only', 'filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    fake.webNavigation.emitCommitted({ ...ready, url: 'https://accounts.evil.example/', documentId: 'DOC2' });
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC3' });
    await settle();
    expect(fake.scripting.executed.length).toBe(2);
  });

  it('6. injects no secret while the vault is locked, drops the fill and shows the locked sign', async () => {
    await start();
    await fake.storage.session.remove('unlocked');
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(injectionsWithSecret()).toBe(0);
    expect(loadSecret).not.toHaveBeenCalled();
    expect(pendingInStorage()).toBeUndefined();
    expect(fake.action.textOf(TAB_ID)).toBe('!');
    expect(fake.action.titleOf(TAB_ID)).toBe('badgeLocked');
  });

  it('6b. a lock removes the pending fill with the key', async () => {
    await start();
    await lock.lock();
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
  });

  it('7. drops the fill when its tab is closed, and keeps it when another tab closes', async () => {
    await start();
    fake.tabs.emitRemoved(TAB_ID + 1);
    await settle();
    expect(pendingInStorage()).toBeDefined();
    fake.tabs.emitRemoved(TAB_ID);
    await settle();
    expect(pendingInStorage()).toBeUndefined();
  });

  it('8. treats a document that is gone before the look as a page without a form', async () => {
    await start();
    fake.scripting.results.push(new Error('No document with id DOC1'), 'filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
    expect(pendingInStorage()).toEqual(PENDING);
    expect(fake.action.texts).toEqual([]);
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC2' });
    await settle();
    expect(injectionsWithSecret()).toBe(1);
  });

  it('never fills after the deadline', async () => {
    await start();
    time = START + 60_001;
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(pendingInStorage()).toBeUndefined();
  });

  it('never fills a subframe or another tab, and keeps waiting for the top frame', async () => {
    await start();
    fake.webNavigation.emitDomReady({ ...ready, frameId: 4, documentId: 'SUB' });
    fake.webNavigation.emitDomReady({ ...ready, tabId: TAB_ID + 1, documentId: 'OTHER' });
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(pendingInStorage()).toBeDefined();
  });

  it('never injects a secret whose own login address is on another origin than the pending one', async () => {
    loadSecret.mockResolvedValue({ ...secret, loginUrl: 'https://discord.com/login', siteOrigins: ['https://discord.com'] });
    await start();
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(injectionsWithSecret()).toBe(0);
    expect(fake.scripting.executed.length).toBe(1);
    expect(pendingInStorage()).toBeUndefined();
  });

  it('injects no secret when reading the entry took until after the deadline', async () => {
    loadSecret.mockImplementation(async () => {
      time = START + 60_001;
      return secret;
    });
    await start();
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
    expect(injectionsWithSecret()).toBe(0);
    expect(fake.action.texts).toEqual([]);
    expect(pendingInStorage()).toBeUndefined();
  });

  it('injects no secret when the vault was locked while the entry was read, and shows the locked sign', async () => {
    loadSecret.mockImplementation(async () => {
      await lock.lock();
      return secret;
    });
    await start();
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(injectionsWithSecret()).toBe(0);
    expect(fake.action.textOf(TAB_ID)).toBe('!');
    expect(pendingInStorage()).toBeUndefined();
  });

  it('ends silently when the entry cannot be read', async () => {
    loadSecret.mockResolvedValue(null);
    await start();
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
    expect(fake.action.texts).toEqual([]);
    expect(pendingInStorage()).toBeUndefined();
  });

  it.each([
    ['without an entry id', { ...PENDING, entryId: undefined }],
    ['without its sites', { ...PENDING, allowedOrigins: undefined }],
    ['with sites that are not text', { ...PENDING, allowedOrigins: [7] }],
    ['with an unknown stage', { ...PENDING, stage: 'all' }],
  ])('ignores a stored pending fill %s', async (_name, stored) => {
    await fake.storage.session.set({ pendingFill: stored });
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
  });

  it('survives a restarted service worker between the click and the page', async () => {
    await start();
    const restarted = new FillCoordinator(fake.api, new LockController(fake.api), loadSecret, () => time);
    fake.scripting.results.push('filled', 'filled');
    await restarted.onNavigation('dom-ready', ready);
    expect(injectionsWithSecret()).toBe(1);
  });
});

describe('fill coordinator: fill this tab', () => {
  const findEntry = vi.fn(async (origin: string) => (origin === LOGIN_ORIGIN ? ENTRY_ID : null));

  beforeEach(() => {
    findEntry.mockClear();
  });

  it('9. injects once into the top frame of the active tab when an entry has exactly its origin', async () => {
    fake.scripting.results.push('filled');
    expect(await fills.fillActiveTab({ id: 7, url: POST_URL }, findEntry)).toBe('filled');
    expect(fake.scripting.executed.length).toBe(1);
    expect(fake.scripting.executed[0]?.target).toEqual({ tabId: 7, frameIds: [0] });
    expect(fake.scripting.executed[0]?.func).toBe(fillInPage);
    expect(requestOf(0)).toEqual({ ...REAL_FILL, onlyOnPath: null });
    expect(fake.action.textOf(7)).toBe('✓');
    expect(pendingInStorage()).toBeUndefined();
  });

  it('9b. injects nothing on a page without an entry, says so and shows the refused sign', async () => {
    expect(await fills.fillActiveTab({ id: 7, url: 'https://evil.example/' }, findEntry)).toBe('no-entry');
    expect(await fills.fillActiveTab({ id: 7, url: `${HELP_ORIGIN}/article/1` }, findEntry)).toBe('no-entry');
    expect(await fills.fillActiveTab({ id: 7, url: 'http://www.instagram.com/accounts/login/' }, findEntry)).toBe('no-entry');
    expect(await fills.fillActiveTab({ id: 7, url: 'chrome://extensions/' }, findEntry)).toBe('no-entry');
    expect(await fills.fillActiveTab({ id: 7 }, findEntry)).toBe('no-entry');
    expect(fake.scripting.executed).toEqual([]);
    expect(fake.action.textOf(7)).toBe('×');
  });

  it('injects nothing while locked and shows the locked sign', async () => {
    await lock.lock();
    expect(await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry)).toBe('locked');
    expect(fake.scripting.executed).toEqual([]);
    expect(fake.action.textOf(7)).toBe('!');
  });

  it('reports a page without a login form', async () => {
    fake.scripting.results.push('no-form');
    expect(await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry)).toBe('no-form');
    expect(fake.action.textOf(7)).toBe('×');
  });

  it('treats an unexpected answer of the page as no fill', async () => {
    fake.scripting.results.push({ outcome: 'filled' });
    expect(await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry)).toBe('no-form');
  });

  it('says that the browser did not allow the injection, with the sign for a missing permission', async () => {
    fake.scripting.results.push(new Error('Cannot access contents of the page.'));
    expect(await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry)).toBe('not-allowed');
    expect(fake.action.textOf(7)).toBe('!');
  });

  it('says that the page is not on the address of the stored login when the entry belongs to another origin', async () => {
    loadSecret.mockResolvedValueOnce({ ...secret, loginUrl: 'https://www.instagram.example/accounts/login/' });
    expect(await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry)).toBe('wrong-address');
    expect(fake.scripting.executed).toEqual([]);
    expect(fake.action.textOf(7)).toBe('×');
  });

  it('passes on the in-page answer that the page left the expected address', async () => {
    fake.scripting.results.push('wrong-address');
    expect(await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry)).toBe('wrong-address');
  });

  it('keeps the address of a refused page out of the console, only its origin', async () => {
    const info = vi.spyOn(console, 'info').mockImplementation(() => undefined);
    fake.scripting.results.push(new Error('Cannot access contents of url "https://www.instagram.com/reset?token=abc123#code=xyz". Extension manifest must request permission.'));
    await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry);
    const logged = info.mock.calls.map((call) => call.join(' ')).join(' | ');
    expect(logged).toContain('not-allowed');
    expect(logged).not.toContain('abc123');
    expect(logged).not.toContain('xyz');
    expect(logged).not.toContain('/reset');
    expect(logged).toContain('https://www.instagram.com');
    info.mockRestore();
  });

  it('writes the reason of every outcome to the service worker console, never a user name or password', async () => {
    const info = vi.spyOn(console, 'info').mockImplementation(() => undefined);
    fake.scripting.results.push('no-form', new Error('Cannot access contents of the page.'));
    await fills.fillActiveTab({ id: 7, url: 'https://evil.example/' }, findEntry);
    await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry);
    await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry);
    const logged = info.mock.calls.map((call) => call.join(' '));
    expect(logged[0]).toContain('no-entry');
    expect(logged[0]).toContain('https://evil.example');
    expect(logged[1]).toContain('no-form');
    expect(logged[1]).toContain(LOGIN_ORIGIN);
    expect(logged.some((line) => line.includes('not-allowed') && line.includes('Cannot access contents of the page.'))).toBe(true);
    expect(logged.at(-1)).toContain('not-allowed');
    expect(logged.filter((line) => line.includes('not-allowed'))).toHaveLength(1);
    expect(logged.at(-1)).toContain(LOGIN_ORIGIN);
    for (const line of logged) {
      expect(line).not.toContain(secret.username);
      expect(line).not.toContain(secret.password);
    }
    info.mockRestore();
  });
});
