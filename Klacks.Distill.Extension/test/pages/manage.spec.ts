// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { VAULT_SERVICE_KEYS } from '../../src/shared/vault-service-keys.js';
import type { FakeChrome } from '../fakes/fake-chrome.js';
import { installFakeChrome, removeFakeChrome } from '../fakes/fake-chrome.js';
import { readText } from '../guards/project-files.js';
import { element, loadPage, press, shown, type } from './load-page.js';

const DISTILL = 'http://127.0.0.1:5080';
const LOGIN_URL = 'https://www.instagram.com/accounts/login/';
const LOGIN_ORIGIN = 'https://www.instagram.com';
const ENTRY_ID = '3f2504e0-4f89-41d3-9a0c-0305e82c3301';
const VAULT_PASSWORD = 'correct horse battery staple';
const SCRIPT_TEXT = '<img src=x onerror=alert(1)>';

let fake: FakeChrome;
let status: { state: string; distillOrigin: string | null; initialized: boolean | null; backoffMs: number };
let entries: unknown[];
let answers: Record<string, unknown>;

function sentOf(messageType: string): unknown[] {
  return fake.runtime.sent.filter((message) => (message as { type: string }).type === messageType);
}

function options(): string[] {
  return Array.from(element<HTMLSelectElement>('entry-service').options).map((option) => option.value);
}

beforeEach(() => {
  fake = installFakeChrome();
  status = { state: 'unlocked', distillOrigin: DISTILL, initialized: true, backoffMs: 0 };
  entries = [];
  answers = {};
  fake.runtime.answer = (message) => {
    const messageType = (message as { type: string }).type;
    if (messageType === 'status') return { ok: true, status };
    if (messageType === 'list-entries') return { ok: true, entries };
    return answers[messageType] ?? { ok: true };
  };
});

afterEach(() => {
  document.body.replaceChildren();
  removeFakeChrome();
});

describe('manage page: what it shows', () => {
  it.each([
    ['unpaired', null, { pair: true, paired: false, create: false, unlock: false, change: false, entries: false, lock: false }],
    ['pairing-invalid', true, { pair: true, paired: true, create: false, unlock: false, change: false, entries: false, lock: false }],
    ['locked', false, { pair: false, paired: true, create: true, unlock: false, change: false, entries: false, lock: false }],
    ['locked', true, { pair: false, paired: true, create: false, unlock: true, change: false, entries: false, lock: false }],
    ['locked', null, { pair: false, paired: true, create: false, unlock: true, change: false, entries: false, lock: false }],
    ['unlocked', true, { pair: false, paired: true, create: false, unlock: false, change: true, entries: true, lock: true }],
  ] as const)('in the state %s with initialised %s', async (state, initialized, expected) => {
    status = { state, distillOrigin: state === 'unpaired' ? null : DISTILL, initialized, backoffMs: 0 };
    await loadPage('manage');
    expect({
      pair: shown('pair-form'),
      paired: shown('paired'),
      create: shown('create-form'),
      unlock: shown('unlock-form'),
      change: shown('change-details'),
      entries: shown('entries'),
      lock: shown('lock'),
    }).toEqual(expected);
    expect(sentOf('status')).toEqual([{ type: 'status', refresh: true }]);
    expect(sentOf('list-entries').length).toBe(state === 'unlocked' ? 1 : 0);
  });

  it.each([
    ['unpaired', null, 'stateUnpaired', 'nextUnpaired'],
    ['pairing-invalid', true, 'statePairingInvalid', 'nextPairingInvalid'],
    ['locked', false, 'stateNoVault', 'nextNoVault'],
    ['locked', true, 'stateLocked', 'nextLocked'],
    ['unlocked', true, 'stateUnlocked', 'nextUnlocked'],
  ] as const)('names the state %s (initialised %s) and its one next step at the top', async (state, initialized, stateKey, nextKey) => {
    status = { state, distillOrigin: state === 'unpaired' ? null : DISTILL, initialized, backoffMs: 0 };
    await loadPage('manage');
    expect(element('state').textContent).toBe(stateKey);
    expect(element('next-step').textContent).toBe(nextKey);
    expect(element('state-card').dataset['view']).toBe(state === 'locked' && initialized === false ? 'no-vault' : state);
  });

  it('shows the paired address as text and suggests Chrome as device name', async () => {
    await loadPage('manage');
    expect(element('paired-address').textContent).toBe(DISTILL);
    expect(element<HTMLInputElement>('device-name').value).toBe('Chrome');
  });

  it('warns that a forgotten vault password cannot be recovered', async () => {
    status = { ...status, state: 'locked', initialized: false };
    await loadPage('manage');
    expect(element('create-form').textContent).toContain('passwordLostWarning');
  });

  it('explains every section in a collapsed help, and the pairing in steps', async () => {
    status = { state: 'unpaired', distillOrigin: null, initialized: null, backoffMs: 0 };
    await loadPage('manage');
    const helps = Array.from(document.querySelectorAll<HTMLDetailsElement>('details.help'));
    expect(helps.map((help) => help.querySelector('p')?.textContent)).toEqual(['helpConnection', 'helpPassword', 'helpEntries']);
    for (const help of helps) {
      expect(help.open).toBe(false);
      expect(help.querySelector('summary')?.textContent).toBe('helpTitle');
    }
    expect(Array.from(element('pair-steps').children).map((step) => step.textContent)).toEqual(['pairStep1', 'pairStep2', 'pairStep3']);
  });

  it('keeps the password change collapsed until it is opened', async () => {
    await loadPage('manage');
    expect(element<HTMLDetailsElement>('change-details').open).toBe(false);
    expect(element('change-details').querySelector('summary')?.textContent).toBe('changePassword');
  });

  it('gives every command icon a translated tooltip and name', async () => {
    await loadPage('manage');
    const icons = Array.from(document.querySelectorAll<HTMLButtonElement>('button.icon'));
    expect(icons.length).toBeGreaterThan(0);
    for (const icon of icons) {
      expect(icon.title).not.toBe('');
      expect(icon.getAttribute('aria-label')).toBe(icon.title);
    }
  });
});

describe('manage page: connection', () => {
  beforeEach(async () => {
    status = { state: 'unpaired', distillOrigin: null, initialized: null, backoffMs: 0 };
    await loadPage('manage');
    fake.calls.length = 0;
    fake.runtime.sent.length = 0;
  });

  it('asks for the host permission of exactly the Distill host first, inside the click, then pairs', async () => {
    await type('distill-address', ' http://127.0.0.1:5080/settings ');
    await type('pairing-code', 'ABCD-EFGH');
    status = { state: 'locked', distillOrigin: DISTILL, initialized: false, backoffMs: 0 };
    await press('pair');
    expect(fake.permissions.requested).toEqual([['http://127.0.0.1/*']]);
    expect(fake.calls.slice(0, 2)).toEqual(['permissions.request', 'runtime.sendMessage']);
    expect(fake.runtime.sent[0]).toEqual({ type: 'pair', address: DISTILL, code: 'ABCD-EFGH', deviceName: 'Chrome' });
    expect(element<HTMLInputElement>('pairing-code').value).toBe('');
    expect(shown('create-form')).toBe(true);
  });

  it('sends nothing when the permission is refused', async () => {
    fake.permissions.requestAnswer = false;
    await type('distill-address', 'https://distill.example.ch');
    await type('pairing-code', 'ABCD-EFGH');
    await press('pair');
    expect(fake.permissions.requested).toEqual([['https://distill.example.ch/*']]);
    expect(fake.runtime.sent).toEqual([]);
    expect(element('message').textContent).toBe('errorPermission');
  });

  it.each(['http://192.168.1.5:5080', 'ftp://distill.example.ch', 'https://user:pw@distill.example.ch'])(
    'asks for nothing and sends nothing for the address %s',
    async (address) => {
      await type('distill-address', address);
      await type('pairing-code', 'ABCD-EFGH');
      await press('pair');
      expect(fake.permissions.requested).toEqual([]);
      expect(fake.runtime.sent).toEqual([]);
      expect(element('message').textContent).toBe('errorAddress');
    },
  );

  it.each([
    ['CodeInvalid', 'errorCodeInvalid'],
    ['TooManyDevices', 'errorTooManyDevices'],
    ['network', 'errorNetwork'],
    ['something-new', 'errorFailed'],
  ])('shows the refusal %s as %s', async (error, key) => {
    answers['pair'] = { ok: false, error };
    await type('distill-address', DISTILL);
    await type('pairing-code', 'ABCD-EFGH');
    await press('pair');
    expect(element('message').textContent).toBe(key);
  });

  it('forgets the pairing only after a question inside the page, and not when the question is cancelled', async () => {
    status = { state: 'locked', distillOrigin: DISTILL, initialized: true, backoffMs: 0 };
    await loadPage('manage');
    expect(shown('forget-confirm')).toBe(false);
    await press('forget');
    expect(shown('forget-confirm')).toBe(true);
    expect(element('forget-confirm').textContent).toContain('forgetQuestion');
    expect(sentOf('forget')).toEqual([]);
    await press('forget-no');
    expect(shown('forget-confirm')).toBe(false);
    expect(sentOf('forget')).toEqual([]);
    await press('forget');
    status = { state: 'unpaired', distillOrigin: null, initialized: null, backoffMs: 0 };
    await press('forget-yes');
    expect(sentOf('forget')).toEqual([{ type: 'forget' }]);
    expect(shown('pair-form')).toBe(true);
    expect(shown('forget-confirm')).toBe(false);
  });
});

describe('manage page: vault password', () => {
  it('creates the vault password only when it is long enough and typed twice the same', async () => {
    status = { ...status, state: 'locked', initialized: false };
    await loadPage('manage');
    await type('create-password', 'elevenchars');
    await type('create-repeat', 'elevenchars');
    await press('create-vault');
    expect(element('message').textContent).toBe('passwordTooShort');
    await type('create-password', VAULT_PASSWORD);
    await type('create-repeat', `${VAULT_PASSWORD}!`);
    await press('create-vault');
    expect(element('message').textContent).toBe('passwordMismatch');
    expect(sentOf('create-vault')).toEqual([]);
    await type('create-repeat', VAULT_PASSWORD);
    status = { ...status, state: 'unlocked', initialized: true };
    await press('create-vault');
    expect(sentOf('create-vault')).toEqual([{ type: 'create-vault', password: VAULT_PASSWORD }]);
    expect(element<HTMLInputElement>('create-password').value).toBe('');
    expect(element<HTMLInputElement>('create-repeat').value).toBe('');
    expect(shown('entries')).toBe(true);
  });

  it('unlocks, shows the duration once and clears the field', async () => {
    status = { ...status, state: 'locked' };
    answers['unlock'] = { ok: true, durationMs: 1_204 };
    await loadPage('manage');
    await type('unlock-password', VAULT_PASSWORD);
    status = { ...status, state: 'unlocked' };
    await press('unlock');
    expect(sentOf('unlock')).toEqual([{ type: 'unlock', password: VAULT_PASSWORD }]);
    expect(element<HTMLInputElement>('unlock-password').value).toBe('');
    expect(element('notice').textContent).toBe('unlockDuration:1204');
    expect(shown('message')).toBe(false);
  });

  it('says why unlocking failed in the alert line', async () => {
    status = { ...status, state: 'locked' };
    answers['unlock'] = { ok: false, error: 'wrong-password', retryAfterMs: 0 };
    await loadPage('manage');
    await type('unlock-password', 'not the vault password');
    await press('unlock');
    expect(element('message').textContent).toBe('errorWrongPassword');
    expect(shown('notice')).toBe(false);
  });

  it('changes the password with the old one, checked like a new one, and clears all three fields', async () => {
    await loadPage('manage');
    await type('change-old', VAULT_PASSWORD);
    await type('change-new', 'a completely new vault password');
    await type('change-repeat', 'a completely new vault passwor');
    await press('change-password');
    expect(element('message').textContent).toBe('passwordMismatch');
    await type('change-repeat', 'a completely new vault password');
    await press('change-password');
    expect(sentOf('change-password')).toEqual([{ type: 'change-password', oldPassword: VAULT_PASSWORD, newPassword: 'a completely new vault password' }]);
    for (const id of ['change-old', 'change-new', 'change-repeat']) expect(element<HTMLInputElement>(id).value).toBe('');
    expect(element('notice').textContent).toBe('passwordChanged');
    expect(element<HTMLDetailsElement>('change-details').open).toBe(false);
  });

  it('locks on its icon', async () => {
    await loadPage('manage');
    status = { ...status, state: 'locked' };
    await press('lock');
    expect(sentOf('lock')).toEqual([{ type: 'lock' }]);
    expect(shown('entries')).toBe(false);
  });

  it('keeps every password field out of the browser\'s own password memory', async () => {
    await loadPage('manage');
    const fields = Array.from(document.querySelectorAll<HTMLInputElement>('input[type="password"]'));
    expect(fields.map((field) => field.id).sort()).toEqual(['change-new', 'change-old', 'change-repeat', 'create-password', 'create-repeat', 'entry-password', 'unlock-password']);
    for (const field of fields) expect(field.autocomplete).toBe('off');
  });
});

async function addLogin(): Promise<void> {
  await press('add-entry');
}

describe('manage page: logins', () => {
  const instagram = { id: ENTRY_ID, serviceKey: 'instagram', loginUrl: LOGIN_URL, loginOrigin: LOGIN_ORIGIN, username: SCRIPT_TEXT, siteOrigins: [LOGIN_ORIGIN, 'https://help.instagram.com'] };

  it('lists service, login address and username as text, and never a password', async () => {
    entries = [{ ...instagram, password: 'S3cret!-pass' }, { id: crypto.randomUUID(), serviceKey: 'discord', loginUrl: null, loginOrigin: null, username: null, siteOrigins: null }];
    await loadPage('manage');
    const rows = Array.from(element('entry-list').children);
    expect(rows.length).toBe(2);
    expect(rows[0]?.textContent).toContain('service_instagram');
    expect(rows[0]?.textContent).toContain(LOGIN_URL);
    expect(rows[0]?.textContent).toContain(SCRIPT_TEXT);
    expect(rows[1]?.textContent).toContain('service_discord');
    expect(rows[1]?.textContent).toContain('entryUnreadable');
    expect(element('entry-list').querySelector('img')).toBeNull();
    expect(document.body.textContent).not.toContain('S3cret!-pass');
    for (const field of Array.from(document.querySelectorAll('input'))) expect(field.value).not.toContain('S3cret!-pass');
  });

  it('says that no login is stored yet, and keeps the form closed until a login is added', async () => {
    await loadPage('manage');
    expect(shown('entries-empty')).toBe(true);
    expect(shown('entry-form')).toBe(false);
    await addLogin();
    expect(shown('entry-form')).toBe(true);
    expect(element('entry-form-title').textContent).toBe('addEntry');
  });

  it('offers only the services that have no login yet', async () => {
    entries = [instagram];
    await loadPage('manage');
    expect(shown('entries-empty')).toBe(false);
    await addLogin();
    expect(options()).toEqual(VAULT_SERVICE_KEYS.filter((key) => key !== 'instagram'));
    expect(element<HTMLSelectElement>('entry-service').options[0]?.textContent).toBe('service_github');
  });

  it('suggests the checked login address of a service, and none where no address was checked', async () => {
    await loadPage('manage');
    await addLogin();
    await type('entry-service', 'instagram');
    expect(element<HTMLInputElement>('entry-login-url').value).toBe(LOGIN_URL);
    await type('entry-service', 'slack');
    expect(element<HTMLInputElement>('entry-login-url').value).toBe('');
    await type('entry-login-url', 'https://team.slack.com/');
    await type('entry-service', 'mastodon');
    expect(element<HTMLInputElement>('entry-login-url').value).toBe('https://team.slack.com/');
  });

  it('asks for the host permission of exactly the login host first, then saves with the sites of the service', async () => {
    await loadPage('manage');
    await addLogin();
    await type('entry-service', 'instagram');
    await type('entry-sites', ' https://help.instagram.com \n\nhttps://about.instagram.com/x\n');
    await type('entry-username', 'owner@example.ch');
    await type('entry-password', 'S3cret!-pass');
    fake.calls.length = 0;
    await press('save-entry');
    expect(fake.permissions.requested).toEqual([['https://www.instagram.com/*']]);
    expect(fake.calls.slice(0, 2)).toEqual(['permissions.request', 'runtime.sendMessage']);
    expect(sentOf('save-entry')).toEqual([
      {
        type: 'save-entry',
        serviceKey: 'instagram',
        loginUrl: LOGIN_URL,
        username: 'owner@example.ch',
        password: 'S3cret!-pass',
        siteOrigins: ['https://help.instagram.com', 'https://about.instagram.com/x'],
      },
    ]);
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
    expect(element<HTMLInputElement>('entry-username').value).toBe('');
    expect(sentOf('list-entries').length).toBe(2);
    expect(element('notice').textContent).toBe('entrySaved:service_instagram');
    expect(shown('entry-form')).toBe(false);
  });

  it('closes the form on cancel and forgets everything typed, also the password', async () => {
    await loadPage('manage');
    await addLogin();
    await type('entry-service', 'instagram');
    await type('entry-username', 'owner@example.ch');
    await type('entry-password', 'S3cret!-pass');
    await press('cancel-entry');
    expect(shown('entry-form')).toBe(false);
    for (const id of ['entry-password', 'entry-username', 'entry-sites']) expect(element<HTMLInputElement>(id).value).toBe('');
    expect(sentOf('save-entry')).toEqual([]);
  });

  it('forgets a typed password and closes the form when the vault gets locked', async () => {
    await loadPage('manage');
    await addLogin();
    await type('entry-password', 'S3cret!-pass');
    status = { ...status, state: 'locked' };
    await press('lock');
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
    expect(element('entry-form').hidden).toBe(true);
  });

  it('drops the listed logins and the typed change of password when the vault gets locked', async () => {
    entries = [instagram];
    await loadPage('manage');
    expect(element('entry-list').children.length).toBeGreaterThan(0);
    await type('change-old', 'old-vault-password');
    await type('change-new', 'new-vault-password');
    await type('change-repeat', 'new-vault-password');
    status = { ...status, state: 'locked' };
    await press('lock');
    expect(element('entry-list').children.length).toBe(0);
    for (const id of ['change-old', 'change-new', 'change-repeat']) expect(element<HTMLInputElement>(id).value).toBe('');
  });

  it('saves nothing when the permission is refused or the login address is not HTTPS', async () => {
    await loadPage('manage');
    await addLogin();
    await type('entry-service', 'slack');
    await type('entry-login-url', 'http://team.slack.com/');
    await type('entry-username', 'owner@example.ch');
    await type('entry-password', 'S3cret!-pass');
    await press('save-entry');
    expect(fake.permissions.requested).toEqual([]);
    expect(element('message').textContent).toBe('errorAddress');
    fake.permissions.requestAnswer = false;
    await type('entry-login-url', 'https://team.slack.com/');
    await press('save-entry');
    expect(fake.permissions.requested).toEqual([['https://team.slack.com/*']]);
    expect(sentOf('save-entry')).toEqual([]);
    expect(element('message').textContent).toBe('errorPermission');
    expect(element<HTMLInputElement>('entry-password').value).toBe('S3cret!-pass');
  });

  const editInstagram = async (): Promise<void> => {
    await press(element('entry-list').querySelector<HTMLElement>('[data-action="edit"]') ?? element('entry-list'));
  };

  it('edits a login with its stored password in the field, masked, and saves it unchanged', async () => {
    entries = [{ ...instagram, username: 'owner@example.ch' }];
    answers['entry-password'] = { ok: true, password: 'S3cret!-pass' };
    await loadPage('manage');
    await editInstagram();
    expect(sentOf('entry-password')).toEqual([{ type: 'entry-password', entryId: ENTRY_ID }]);
    expect(element<HTMLSelectElement>('entry-service').value).toBe('instagram');
    expect(element<HTMLInputElement>('entry-login-url').value).toBe(LOGIN_URL);
    expect(element<HTMLTextAreaElement>('entry-sites').value).toBe('https://help.instagram.com');
    expect(element<HTMLInputElement>('entry-username').value).toBe('owner@example.ch');
    expect(element<HTMLInputElement>('entry-password').value).toBe('S3cret!-pass');
    expect(element<HTMLInputElement>('entry-password').type).toBe('password');
    expect(document.body.textContent).not.toContain('S3cret!-pass');
    expect(shown('entry-form')).toBe(true);
    expect(element('entry-form-title').textContent).toBe('editEntry:service_instagram');
    await type('entry-username', 'renamed@example.ch');
    await press('save-entry');
    expect(sentOf('save-entry')).toEqual([
      { type: 'save-entry', serviceKey: 'instagram', loginUrl: LOGIN_URL, username: 'renamed@example.ch', password: 'S3cret!-pass', siteOrigins: ['https://help.instagram.com'] },
    ]);
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
  });

  it('takes the filled-in stored password out again once the service, the login address or the sites change', async () => {
    entries = [{ ...instagram, username: 'owner@example.ch' }];
    answers['entry-password'] = { ok: true, password: 'S3cret!-pass' };
    await loadPage('manage');
    await editInstagram();
    await type('entry-login-url', 'https://evil.example/login');
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
    await press('cancel-entry');
    await editInstagram();
    await type('entry-sites', 'https://other.example');
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
    await press('cancel-entry');
    await editInstagram();
    await type('entry-service', 'github');
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
    await press('cancel-entry');
    await editInstagram();
    await type('entry-password', '');
    await type('entry-password', 'N3w!-pass-word');
    await type('entry-login-url', 'https://www.instagram.com/login/');
    expect(element<HTMLInputElement>('entry-password').value).toBe('N3w!-pass-word');
    await press('cancel-entry');
    await editInstagram();
    await type('entry-password', 'S3cret!-pass-plus');
    await type('entry-login-url', 'https://evil.example/login');
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
  });

  it('keeps a stored password that arrives after the login address changed out of the form', async () => {
    entries = [{ ...instagram, username: 'owner@example.ch' }];
    let release: (answer: unknown) => void = () => undefined;
    answers['entry-password'] = new Promise((resolve) => {
      release = resolve;
    });
    await loadPage('manage');
    await editInstagram();
    await type('entry-login-url', 'https://evil.example/login');
    release({ ok: true, password: 'S3cret!-pass' });
    await type('entry-username', 'owner@example.ch');
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
  });

  it('clears the edit form with its password when the vault locks by itself', async () => {
    entries = [{ ...instagram, username: 'owner@example.ch' }];
    answers['entry-password'] = { ok: true, password: 'S3cret!-pass' };
    await loadPage('manage');
    await editInstagram();
    expect(element<HTMLInputElement>('entry-password').value).toBe('S3cret!-pass');
    status = { ...status, state: 'locked' };
    fake.storage.onChanged.emit({ unlocked: { oldValue: { vaultId: 'x' } } }, 'session');
    await type('entry-username', 'owner@example.ch');
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
    expect(element('entry-form').hidden).toBe(true);
  });

  it('leaves the password field empty when the stored password cannot be read, so an empty field keeps it', async () => {
    entries = [{ ...instagram, username: 'owner@example.ch' }];
    answers['entry-password'] = { ok: false, error: 'locked' };
    await loadPage('manage');
    await editInstagram();
    expect(element<HTMLInputElement>('entry-password').value).toBe('');
    await press('save-entry');
    expect(sentOf('save-entry')).toEqual([
      { type: 'save-entry', serviceKey: 'instagram', loginUrl: LOGIN_URL, username: 'owner@example.ch', password: '', siteOrigins: ['https://help.instagram.com'] },
    ]);
  });

  it('puts a late stored password into no form that was closed meanwhile, and never over a typed one', async () => {
    entries = [{ ...instagram, username: 'owner@example.ch' }];
    let release: (answer: unknown) => void = () => undefined;
    answers['entry-password'] = new Promise((resolve) => {
      release = resolve;
    });
    await loadPage('manage');
    await editInstagram();
    await press('cancel-entry');
    await addLogin();
    release({ ok: true, password: 'S3cret!-pass' });
    await type('entry-username', 'someone');
    expect(element<HTMLInputElement>('entry-password').value).toBe('');

    answers['entry-password'] = new Promise((resolve) => {
      release = resolve;
    });
    await press('cancel-entry');
    await editInstagram();
    await type('entry-password', 'N3w!-pass-word');
    release({ ok: true, password: 'S3cret!-pass' });
    await type('entry-username', 'owner@example.ch');
    expect(element<HTMLInputElement>('entry-password').value).toBe('N3w!-pass-word');
  });

  it('shows and masks the password with the eye icon, in the add form too, and masks it again whenever the form closes', async () => {
    await loadPage('manage');
    await addLogin();
    const eye = element<HTMLButtonElement>('entry-password-reveal');
    expect(eye.getAttribute('aria-label')).toBe('showPassword');
    expect(eye.getAttribute('aria-pressed')).toBe('false');
    await type('entry-password', 'S3cret!-pass');
    await press(eye);
    expect(element<HTMLInputElement>('entry-password').type).toBe('text');
    expect(eye.getAttribute('aria-pressed')).toBe('true');
    expect(eye.getAttribute('aria-label')).toBe('hidePassword');
    await press(eye);
    expect(element<HTMLInputElement>('entry-password').type).toBe('password');
    await press(eye);
    await press('cancel-entry');
    expect(element<HTMLInputElement>('entry-password').type).toBe('password');
    expect(eye.getAttribute('aria-pressed')).toBe('false');
    await addLogin();
    await press(eye);
    status = { ...status, state: 'locked' };
    await press('lock');
    expect(element<HTMLInputElement>('entry-password').type).toBe('password');
  });

  it.each(['de', 'en', 'fr', 'it'])('labels the password field plainly in %s, without asking to leave it empty', (locale) => {
    const messages = JSON.parse(readText(`static/_locales/${locale}/messages.json`)) as Record<string, { message: string }>;
    expect(messages['password']?.message).toMatch(/^[^()]+$/);
    expect(messages['showPassword']?.message).not.toBe('');
    expect(messages['hidePassword']?.message).not.toBe('');
  });

  it('stays on the edited service when saving is refused, and returns to the unused services once it is saved', async () => {
    entries = [{ ...instagram, username: 'owner@example.ch' }];
    answers['save-entry'] = { ok: false, error: 'network' };
    await loadPage('manage');
    await press(element('entry-list').querySelector<HTMLElement>('[data-action="edit"]') ?? element('entry-list'));
    await type('entry-password', 'N3w!-pass-word');
    await press('save-entry');
    expect(element('message').textContent).toBe('errorNetwork');
    expect(element<HTMLSelectElement>('entry-service').value).toBe('instagram');
    expect(element<HTMLInputElement>('entry-username').value).toBe('owner@example.ch');
    answers['save-entry'] = { ok: true };
    await press('save-entry');
    expect(shown('message')).toBe(false);
    expect(element('notice').textContent).toBe('entrySaved:service_instagram');
    await addLogin();
    expect(options()).toEqual(VAULT_SERVICE_KEYS.filter((key) => key !== 'instagram'));
    expect(element<HTMLInputElement>('entry-login-url').value).toBe('https://github.com/login');
  });

  it('deletes a login only after a question inside its row, and not when the question is cancelled', async () => {
    entries = [{ ...instagram, username: 'owner@example.ch' }];
    await loadPage('manage');
    const row = (): HTMLElement => element('entry-list').querySelector<HTMLElement>('li') ?? element('entry-list');
    const part = (selector: string): HTMLElement => row().querySelector<HTMLElement>(selector) ?? row();
    expect(part('[data-action="delete"]').title).toBe('delete');
    expect(part('[data-part="confirm"]').hidden).toBe(true);
    await press(part('[data-action="delete"]'));
    expect(sentOf('delete-entry')).toEqual([]);
    expect(part('[data-part="confirm"]').hidden).toBe(false);
    expect(part('[data-part="question"]').textContent).toBe('deleteQuestion:service_instagram');
    await press(part('[data-action="delete-no"]'));
    expect(part('[data-part="confirm"]').hidden).toBe(true);
    expect(sentOf('delete-entry')).toEqual([]);
    await press(part('[data-action="delete"]'));
    entries = [];
    await press(part('[data-action="delete-yes"]'));
    expect(sentOf('delete-entry')).toEqual([{ type: 'delete-entry', entryId: ENTRY_ID }]);
    expect(element('entry-list').children.length).toBe(0);
    expect(element('notice').textContent).toBe('entryDeleted:service_instagram');
  });

  it.each([
    ['TooManyEntries', 'errorTooManyEntries'],
    ['ServiceKeyTaken', 'errorServiceTaken'],
    ['needs-unlock', 'errorConflict'],
    ['invalid-entry', 'errorInvalid'],
    ['pairing-invalid', 'errorUnauthorized'],
    ['password-required', 'errorPasswordRequired'],
    ['duplicate-entry', 'errorDuplicate'],
  ])('shows the refusal %s as %s and keeps what was typed', async (error, key) => {
    answers['save-entry'] = { ok: false, error };
    await loadPage('manage');
    await addLogin();
    await type('entry-service', 'instagram');
    await type('entry-username', 'owner@example.ch');
    await type('entry-password', 'S3cret!-pass');
    await press('save-entry');
    expect(element('message').textContent).toBe(key);
    expect(element<HTMLInputElement>('entry-username').value).toBe('owner@example.ch');
  });
});
