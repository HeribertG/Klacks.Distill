// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { FillCoordinator } from '../../src/background/fill-coordinator.js';
import { LockController } from '../../src/background/lock-controller.js';
import type { Pairing } from '../../src/background/pairing.interface.js';
import { Router } from '../../src/background/router.js';
import { savePairing } from '../../src/background/session-store.js';
import type { VaultService } from '../../src/background/vault-service.js';
import { MESSAGE_TYPES } from '../../src/shared/messages.js';
import { FakeChrome } from '../fakes/fake-chrome.js';

const ENTRY_ID = '3f2504e0-4f89-41d3-9a0c-0305e82c3301';
const LOGIN_URL = 'https://www.instagram.com/accounts/login/';
const pairing: Pairing = {
  distillOrigin: 'http://127.0.0.1:5080',
  deviceId: '7c9e6679-7425-40de-944b-e07fc1f90ae7',
  token: 'distill_vault_0123456789abcdef',
  invalid: false,
};
const STATUS = { state: 'locked', distillOrigin: pairing.distillOrigin, initialized: true, backoffMs: 0 };
const NOTE_URL = 'https://www.instagram.com/p/abc/';
const OPEN = { type: 'open-entry', serviceKey: 'instagram', url: NOTE_URL };
const ENTRIES = [
  { id: ENTRY_ID, serviceKey: 'instagram', loginUrl: LOGIN_URL, loginOrigin: 'https://www.instagram.com', username: 'owner@example.ch', siteOrigins: ['https://www.instagram.com'] },
];
const OK = { ok: true };
const PAGE_TYPES = Object.values(MESSAGE_TYPES).filter((type) => type !== MESSAGE_TYPES.openEntry);

let fake: FakeChrome;
let lock: LockController;
let touch: ReturnType<typeof vi.spyOn>;
let router: Router;
let open: ReturnType<typeof vi.fn<(serviceKey: string, url: string, distillTabId: number) => Promise<boolean>>>;
let extensionPage: object;
let distillPage: object;
const vault = {
  status: vi.fn(async () => STATUS),
  pair: vi.fn(async () => OK),
  forget: vi.fn(async () => OK),
  unlock: vi.fn(async () => ({ ok: true, durationMs: 812 })),
  createVault: vi.fn(async () => OK),
  changePassword: vi.fn(async () => OK),
  listEntries: vi.fn(async () => ({ ok: true, entries: ENTRIES })),
  saveEntry: vi.fn(async () => OK),
  deleteEntry: vi.fn(async () => OK),
  entryPassword: vi.fn(async () => ({ ok: true, password: 'S3cret!-pass' })),
  findEntryByOrigin: vi.fn(async () => ENTRY_ID),
};
const fills = { fillActiveTab: vi.fn(async () => 'filled') };

function vaultCalls(): number {
  return Object.values(vault).reduce((sum, method) => sum + method.mock.calls.length, 0);
}

beforeEach(async () => {
  vi.clearAllMocks();
  fake = new FakeChrome();
  await savePairing(fake.api, pairing);
  lock = new LockController(fake.api);
  touch = vi.spyOn(lock, 'touch');
  open = vi.fn(async () => true);
  router = new Router(fake.api, lock, vault as unknown as VaultService, fills as unknown as FillCoordinator, open);
  const origin = `chrome-extension://${fake.runtime.id}`;
  extensionPage = { id: fake.runtime.id, origin, url: `${origin}/pages/manage.html` };
  distillPage = { id: fake.runtime.id, tab: { id: 7 }, frameId: 0, origin: pairing.distillOrigin, url: `${pairing.distillOrigin}/notes` };
});

function handle(message: unknown, sender: object): Promise<unknown> {
  return router.handle(message, sender as chrome.runtime.MessageSender);
}

describe('router: the Distill page', () => {
  it('1. may only propose a link to open, and learns only whether the extension opened it', async () => {
    expect(await handle(OPEN, distillPage)).toEqual({ handled: true });
    expect(open).toHaveBeenCalledExactlyOnceWith('instagram', NOTE_URL, 7);
    open.mockResolvedValueOnce(false);
    expect(await handle(OPEN, distillPage)).toEqual({ handled: false });
    expect(vaultCalls()).toBe(0);
  });

  it('1. answers that it did not open the link when opening fails', async () => {
    open.mockRejectedValueOnce(new Error('S3cret!-pass leaked'));
    expect(await handle(OPEN, distillPage)).toEqual({ handled: false });
  });

  it('1. can never read the password of a login', async () => {
    expect(await handle({ type: 'entry-password', entryId: ENTRY_ID }, distillPage)).toBeUndefined();
    expect(vault.entryPassword).not.toHaveBeenCalled();
  });

  it.each(PAGE_TYPES)('1. is ignored when it sends %s', async (type) => {
    const message = { type, password: 'correct horse battery staple', oldPassword: 'x', newPassword: 'y', entryId: ENTRY_ID, refresh: true };
    expect(await handle(message, distillPage)).toBeUndefined();
    expect(vaultCalls()).toBe(0);
    expect(fills.fillActiveTab).not.toHaveBeenCalled();
    expect(open).not.toHaveBeenCalled();
    expect(fake.storage.session.dump()).toEqual({});
  });

  it.each([
    ['a service key that is not known', { ...OPEN, serviceKey: 'telegram' }],
    ['an inherited name as service key', { ...OPEN, serviceKey: 'constructor' }],
    ['no service key', { ...OPEN, serviceKey: undefined }],
    ['a service key that is not text', { ...OPEN, serviceKey: ['instagram'] }],
    ['no address', { ...OPEN, url: undefined }],
    ['an address that is not text', { ...OPEN, url: { href: NOTE_URL } }],
    ['an overlong address', { ...OPEN, url: `https://www.instagram.com/${'x'.repeat(2_048)}` }],
  ])('1. opens nothing for %s and says so', async (_name, message) => {
    expect(await handle(message, distillPage)).toEqual({ handled: false });
    expect(open).not.toHaveBeenCalled();
  });

  it('1. passes on nothing but the service key and the address', async () => {
    await handle({ ...OPEN, entryId: ENTRY_ID, loginUrl: 'https://evil.example/', tabId: 99, siteOrigins: ['https://evil.example'] }, distillPage);
    expect(open).toHaveBeenCalledExactlyOnceWith('instagram', NOTE_URL, 7);
  });
});

describe('router: the extension pages', () => {
  it('2. passes every page command to its handler', async () => {
    expect(await handle({ type: 'status', refresh: true }, extensionPage)).toEqual({ ok: true, status: STATUS });
    expect(vault.status).toHaveBeenCalledExactlyOnceWith(true);
    expect(await handle({ type: 'status' }, extensionPage)).toEqual({ ok: true, status: STATUS });
    expect(vault.status).toHaveBeenLastCalledWith(false);
    expect(await handle({ type: 'pair', address: 'http://127.0.0.1:5080', code: 'ABCD-EFGH', deviceName: 'Chrome' }, extensionPage)).toEqual(OK);
    expect(vault.pair).toHaveBeenCalledExactlyOnceWith('http://127.0.0.1:5080', 'ABCD-EFGH', 'Chrome');
    expect(await handle({ type: 'forget' }, extensionPage)).toEqual(OK);
    expect(vault.forget).toHaveBeenCalledTimes(1);
    expect(await handle({ type: 'unlock', password: 'correct horse' }, extensionPage)).toEqual({ ok: true, durationMs: 812 });
    expect(vault.unlock).toHaveBeenCalledExactlyOnceWith('correct horse');
    expect(await handle({ type: 'create-vault', password: 'correct horse' }, extensionPage)).toEqual(OK);
    expect(vault.createVault).toHaveBeenCalledExactlyOnceWith('correct horse');
    expect(await handle({ type: 'change-password', oldPassword: 'old one', newPassword: 'new one' }, extensionPage)).toEqual(OK);
    expect(vault.changePassword).toHaveBeenCalledExactlyOnceWith('old one', 'new one');
    expect(await handle({ type: 'list-entries' }, extensionPage)).toEqual({ ok: true, entries: ENTRIES });
    const draft = { serviceKey: 'instagram', loginUrl: LOGIN_URL, username: 'owner@example.ch', password: 'S3cret!-pass', siteOrigins: ['https://help.instagram.com'] };
    expect(await handle({ type: 'save-entry', ...draft, extra: 'dropped' }, extensionPage)).toEqual(OK);
    expect(vault.saveEntry).toHaveBeenCalledExactlyOnceWith(draft);
    expect(await handle({ type: 'delete-entry', entryId: ENTRY_ID }, extensionPage)).toEqual(OK);
    expect(vault.deleteEntry).toHaveBeenCalledExactlyOnceWith(ENTRY_ID);
    expect(await handle({ type: 'entry-password', entryId: ENTRY_ID }, extensionPage)).toEqual({ ok: true, password: 'S3cret!-pass' });
    expect(vault.entryPassword).toHaveBeenCalledExactlyOnceWith(ENTRY_ID);
    expect(open).not.toHaveBeenCalled();
  });

  it('2. locks on demand', async () => {
    await lock.unlock({ vaultId: '0f8fad5b-d9cb-469f-a165-70867728950e', keyVersion: 1, rawKeyB64: 'a2V5' });
    expect(await handle({ type: 'lock' }, extensionPage)).toEqual(OK);
    expect(await lock.current()).toBeNull();
  });

  it('2. fills the active tab of the current window', async () => {
    fake.tabs.activeTab = { id: 7, url: LOGIN_URL };
    expect(await handle({ type: 'fill-active-tab' }, extensionPage)).toEqual({ ok: true, outcome: 'filled' });
    expect(fills.fillActiveTab).toHaveBeenCalledTimes(1);
    const [tab, findEntry] = fills.fillActiveTab.mock.calls[0] as unknown as [{ id: number }, (origin: string) => Promise<string | null>];
    expect(tab.id).toBe(7);
    expect(await findEntry('https://www.instagram.com')).toBe(ENTRY_ID);
    expect(vault.findEntryByOrigin).toHaveBeenCalledExactlyOnceWith('https://www.instagram.com');
    fills.fillActiveTab.mockResolvedValueOnce('locked');
    expect(await handle({ type: 'fill-active-tab' }, extensionPage)).toEqual({ ok: false, outcome: 'locked' });
    fake.tabs.activeTab = null;
    expect(await handle({ type: 'fill-active-tab' }, extensionPage)).toEqual({ ok: false, outcome: 'refused' });
  });

  it.each([
    ['an unknown type', { type: 'export-all' }],
    ['the command of the Distill page', OPEN],
    ['no type', { password: 'x' }],
    ['a text', 'unlock'],
    ['nothing', null],
    ['an inherited type name', { type: 'constructor' }],
  ])('2. answers unknown-message for %s', async (_name, message) => {
    expect(await handle(message, extensionPage)).toEqual({ ok: false, error: 'unknown-message' });
    expect(vaultCalls()).toBe(0);
    expect(open).not.toHaveBeenCalled();
  });

  it.each([
    ['unlock without a password', { type: 'unlock' }],
    ['unlock with a number', { type: 'unlock', password: 7 }],
    ['pair without a code', { type: 'pair', address: 'http://127.0.0.1:5080', deviceName: 'Chrome' }],
    ['change-password without the new one', { type: 'change-password', oldPassword: 'old one' }],
    ['save-entry without a username', { type: 'save-entry', serviceKey: 'instagram', loginUrl: LOGIN_URL, password: 'x', siteOrigins: [] }],
    ['save-entry without its sites', { type: 'save-entry', serviceKey: 'instagram', loginUrl: LOGIN_URL, username: 'u', password: 'x' }],
    ['save-entry with a site that is not text', { type: 'save-entry', serviceKey: 'instagram', loginUrl: LOGIN_URL, username: 'u', password: 'x', siteOrigins: [7] }],
    ['save-entry with more sites than an entry can hold', { type: 'save-entry', serviceKey: 'instagram', loginUrl: LOGIN_URL, username: 'u', password: 'x', siteOrigins: Array.from({ length: 9 }, () => 'https://help.instagram.com') }],
    ['delete-entry without an id', { type: 'delete-entry' }],
    ['entry-password without an id', { type: 'entry-password' }],
    ['entry-password with an id that is not text', { type: 'entry-password', entryId: 7 }],
  ])('2. answers invalid-message for %s', async (_name, message) => {
    expect(await handle(message, extensionPage)).toEqual({ ok: false, error: 'invalid-message' });
    expect(vaultCalls()).toBe(0);
  });

  it('answers with a fixed word when a handler fails, never with the failure text', async () => {
    vault.unlock.mockRejectedValueOnce(new Error('S3cret!-pass leaked'));
    expect(await handle({ type: 'unlock', password: 'S3cret!-pass' }, extensionPage)).toEqual({ ok: false, error: 'failed' });
  });

  it('5. gives the list of entries as the vault service built it, without a password', async () => {
    const answer = await handle({ type: 'list-entries' }, extensionPage);
    expect(answer).toEqual({ ok: true, entries: ENTRIES });
    expect(JSON.stringify(answer)).not.toContain('password');
  });
});

describe('router: everyone else', () => {
  const strangers: [string, () => object][] = [
    ['a subframe of the Distill page', () => ({ ...distillPage, frameId: 3 })],
    ['a page on another port of the Distill host', () => ({ ...distillPage, origin: 'http://127.0.0.1:3000', url: 'http://127.0.0.1:3000/notes' })],
    ['a foreign page', () => ({ ...distillPage, origin: 'https://evil.example', url: 'https://evil.example/' })],
    ['another extension', () => ({ ...extensionPage, id: 'ponmlkjihgfedcbaponmlkjihgfedcba' })],
    ['a sender without any detail', () => ({})],
  ];

  it.each(strangers)('3. ignores %s', async (_name, sender) => {
    for (const type of Object.values(MESSAGE_TYPES)) {
      expect(await handle({ ...OPEN, type, entryId: ENTRY_ID, password: 'correct horse battery staple' }, sender())).toBeUndefined();
    }
    expect(vaultCalls()).toBe(0);
    expect(open).not.toHaveBeenCalled();
    expect(fills.fillActiveTab).not.toHaveBeenCalled();
    expect(touch).not.toHaveBeenCalled();
  });

  it('3. ignores the Distill page once the pairing is gone or refused', async () => {
    await savePairing(fake.api, { ...pairing, invalid: true });
    expect(await handle(OPEN, distillPage)).toBeUndefined();
    await fake.storage.local.clear();
    expect(await handle(OPEN, distillPage)).toBeUndefined();
    expect(open).not.toHaveBeenCalled();
  });
});

describe('router: use keeps the vault open', () => {
  it('4. renews the auto-lock time on every handled message and on every link the vault opened, and on no other', async () => {
    open.mockResolvedValueOnce(false);
    await handle(OPEN, distillPage);
    expect(touch).toHaveBeenCalledTimes(0);
    await handle(OPEN, distillPage);
    expect(touch).toHaveBeenCalledTimes(1);
    await handle({ type: 'list-entries' }, extensionPage);
    expect(touch).toHaveBeenCalledTimes(2);
    await handle({ type: 'status' }, extensionPage);
    expect(touch).toHaveBeenCalledTimes(3);
    await handle({ type: 'unlock' }, distillPage);
    await handle({ type: 'export-all' }, extensionPage);
    expect(touch).toHaveBeenCalledTimes(3);
  });
});
