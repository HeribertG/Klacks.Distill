// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { beforeEach, describe, expect, it, vi } from 'vitest';
import { FillCoordinator } from '../../src/background/fill-coordinator.js';
import { LockController } from '../../src/background/lock-controller.js';
import type { EntrySecret } from '../../src/crypto/entry-secret.interface.js';
import { fillInPage } from '../../src/fill/fill-in-page.js';
import { FakeChrome, settle } from '../fakes/fake-chrome.js';
import type { FakeNavigationDetails } from '../fakes/fake-chrome.js';

const START = 1_800_000_000_000;
const TAB_ID = 100;
const ENTRY_ID = '3f2504e0-4f89-41d3-9a0c-0305e82c3301';
const ORIGIN = 'https://www.instagram.com';
const LOGIN_URL = 'https://www.instagram.com/accounts/login/';
const secret: EntrySecret = { loginUrl: LOGIN_URL, username: 'owner@example.ch', password: 'S3cret!-pass' };
const ready: FakeNavigationDetails = { tabId: TAB_ID, frameId: 0, url: LOGIN_URL, documentId: 'DOC1' };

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
  loadSecret = vi.fn(async () => secret);
  fills = new FillCoordinator(fake.api, lock, loadSecret, () => time);
  fills.listen();
});

function pendingInStorage(): unknown {
  return fake.storage.session.dump()['pendingFill'];
}

describe('fill coordinator: a fill started from Distill', () => {
  it('1. stores the pending fill without any secret', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    expect(pendingInStorage()).toEqual({ tabId: TAB_ID, entryId: ENTRY_ID, expectedOrigin: ORIGIN, deadline: START + 60_000, stage: 'full' });
    const stored = `${fake.storage.session.json()}${fake.storage.local.json()}`;
    expect(stored).not.toContain('username');
    expect(stored).not.toContain('password');
    expect(stored).not.toContain(secret.password);
    expect(loadSecret).not.toHaveBeenCalled();
  });

  it('2. drops the fill when the top frame commits to another origin, and never injects', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.webNavigation.emitCommitted({ ...ready, url: 'https://evil.example/login' });
    await settle();
    expect(pendingInStorage()).toBeUndefined();
    fake.webNavigation.emitDomReady({ ...ready, url: 'https://evil.example/login' });
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(loadSecret).not.toHaveBeenCalled();
    expect(fake.action.textOf(TAB_ID)).toBe('×');
  });

  it('3. injects once into the ready document of the exact origin and shows the filled sign', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.scripting.results.push('filled');
    fake.webNavigation.emitCommitted(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
    const [injection] = fake.scripting.executed;
    expect(injection?.target).toEqual({ tabId: TAB_ID, documentIds: ['DOC1'] });
    expect(injection?.func).toBe(fillInPage);
    expect(Object.keys(injection ?? {}).sort()).toEqual(['args', 'func', 'target']);
    expect(injection?.args).toEqual([{ expectedOrigin: ORIGIN, username: secret.username, password: secret.password, mode: 'full', waitMs: 8_000, pollMs: 250 }]);
    expect(loadSecret).toHaveBeenCalledExactlyOnceWith(ENTRY_ID);
    expect(fake.action.textOf(TAB_ID)).toBe('✓');
    expect(pendingInStorage()).toBeUndefined();
    expect(fake.storage.session.json()).not.toContain(secret.password);
  });

  it('4. is one-shot: a second ready document after the fill gets nothing', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC2' });
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
  });

  it('4b. is one-shot even when two ready events arrive at the same moment', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.scripting.results.push('filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC2' });
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
  });

  it('5. after a username-only step fills the password once on the same origin, then nothing more', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.scripting.results.push('username-only', 'filled', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(pendingInStorage()).toEqual({ tabId: TAB_ID, entryId: ENTRY_ID, expectedOrigin: ORIGIN, deadline: START + 60_000, stage: 'password-only' });
    time = START + 30_000;
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC2' });
    await settle();
    expect(fake.scripting.executed.length).toBe(2);
    expect(fake.scripting.executed[1]?.target).toEqual({ tabId: TAB_ID, documentIds: ['DOC2'] });
    expect((fake.scripting.executed[1]?.args?.[0] as { mode: string }).mode).toBe('password-only');
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC3' });
    await settle();
    expect(fake.scripting.executed.length).toBe(2);
  });

  it('5b. drops the password step when the login moves to another origin in between', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.scripting.results.push('username-only', 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    fake.webNavigation.emitCommitted({ ...ready, url: 'https://accounts.evil.example/', documentId: 'DOC2' });
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC3' });
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
  });

  it('6. does not inject while the vault is locked, drops the fill and shows the locked sign', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    await fake.storage.session.remove('unlocked');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(loadSecret).not.toHaveBeenCalled();
    expect(pendingInStorage()).toBeUndefined();
    expect(fake.action.textOf(TAB_ID)).toBe('!');
    expect(fake.action.titleOf(TAB_ID)).toBe('badgeLocked');
  });

  it('6b. a lock removes the pending fill with the key', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    await lock.lock();
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
  });

  it('7. drops the fill when its tab is closed, and keeps it when another tab closes', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.tabs.emitRemoved(TAB_ID + 1);
    await settle();
    expect(pendingInStorage()).toBeDefined();
    fake.tabs.emitRemoved(TAB_ID);
    await settle();
    expect(pendingInStorage()).toBeUndefined();
  });

  it('8. does not retry when the document is gone before the injection', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.scripting.results.push(new Error('No document with id DOC1'), 'filled');
    fake.webNavigation.emitDomReady(ready);
    await settle();
    fake.webNavigation.emitDomReady({ ...ready, documentId: 'DOC2' });
    await settle();
    expect(fake.scripting.executed.length).toBe(1);
    expect(pendingInStorage()).toBeUndefined();
    expect(fake.action.textOf(TAB_ID)).toBe('×');
  });

  it('never fills after the deadline', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    time = START + 60_001;
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(pendingInStorage()).toBeUndefined();
  });

  it('never fills a subframe or another tab, and keeps waiting for the top frame', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.webNavigation.emitDomReady({ ...ready, frameId: 4, documentId: 'SUB' });
    fake.webNavigation.emitDomReady({ ...ready, tabId: TAB_ID + 1, documentId: 'OTHER' });
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(pendingInStorage()).toBeDefined();
  });

  it('never injects a secret whose own login address is on another origin than the pending one', async () => {
    loadSecret.mockResolvedValue({ ...secret, loginUrl: 'https://discord.com/login' });
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(fake.action.textOf(TAB_ID)).toBe('×');
  });

  it('shows the refused sign when the entry cannot be read', async () => {
    loadSecret.mockResolvedValue(null);
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
    expect(fake.action.textOf(TAB_ID)).toBe('×');
    expect(pendingInStorage()).toBeUndefined();
  });

  it('ignores a stored pending fill of the wrong shape', async () => {
    await fake.storage.session.set({ pendingFill: { tabId: TAB_ID, expectedOrigin: ORIGIN, stage: 'full' } });
    fake.webNavigation.emitDomReady(ready);
    await settle();
    expect(fake.scripting.executed).toEqual([]);
  });

  it('survives a restarted service worker between the click and the page', async () => {
    await fills.startPending(TAB_ID, ENTRY_ID, ORIGIN);
    const restartedFake = fake;
    const restarted = new FillCoordinator(restartedFake.api, new LockController(restartedFake.api), loadSecret, () => time);
    restartedFake.scripting.results.push('filled');
    await restarted.onNavigation('dom-ready', ready);
    expect(restartedFake.scripting.executed.length).toBe(1);
  });
});

describe('fill coordinator: fill this tab', () => {
  const findEntry = vi.fn(async (origin: string) => (origin === ORIGIN ? ENTRY_ID : null));

  beforeEach(() => {
    findEntry.mockClear();
  });

  it('9. injects once into the top frame of the active tab when an entry has exactly its origin', async () => {
    fake.scripting.results.push('filled');
    expect(await fills.fillActiveTab({ id: 7, url: LOGIN_URL }, findEntry)).toBe('filled');
    expect(fake.scripting.executed.length).toBe(1);
    expect(fake.scripting.executed[0]?.target).toEqual({ tabId: 7, frameIds: [0] });
    expect(fake.scripting.executed[0]?.func).toBe(fillInPage);
    expect((fake.scripting.executed[0]?.args?.[0] as { expectedOrigin: string }).expectedOrigin).toBe(ORIGIN);
    expect(fake.action.textOf(7)).toBe('✓');
    expect(pendingInStorage()).toBeUndefined();
  });

  it('9b. injects nothing on a page without an entry and shows the refused sign', async () => {
    expect(await fills.fillActiveTab({ id: 7, url: 'https://evil.example/' }, findEntry)).toBe('refused');
    expect(await fills.fillActiveTab({ id: 7, url: 'http://www.instagram.com/accounts/login/' }, findEntry)).toBe('refused');
    expect(await fills.fillActiveTab({ id: 7, url: 'chrome://extensions/' }, findEntry)).toBe('refused');
    expect(await fills.fillActiveTab({ id: 7 }, findEntry)).toBe('refused');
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
});
