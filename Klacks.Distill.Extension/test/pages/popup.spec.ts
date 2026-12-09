// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import type { FakeChrome } from '../fakes/fake-chrome.js';
import { installFakeChrome, removeFakeChrome } from '../fakes/fake-chrome.js';
import { element, loadPage, press, shown, type } from './load-page.js';

const DISTILL = 'http://127.0.0.1:5080';

let fake: FakeChrome;
let state: string;
let answers: Record<string, unknown>;

function sentOf(messageType: string): unknown[] {
  return fake.runtime.sent.filter((message) => (message as { type: string }).type === messageType);
}

beforeEach(() => {
  fake = installFakeChrome();
  state = 'locked';
  answers = {};
  fake.runtime.answer = (message) => {
    const messageType = (message as { type: string }).type;
    if (messageType === 'status') return { ok: true, status: { state, distillOrigin: DISTILL, initialized: true, backoffMs: 0 } };
    return answers[messageType] ?? { ok: true };
  };
});

afterEach(() => {
  document.body.replaceChildren();
  removeFakeChrome();
});

describe('popup', () => {
  it.each([
    ['unpaired', 'stateUnpaired'],
    ['pairing-invalid', 'statePairingInvalid'],
    ['locked', 'stateLocked'],
    ['unlocked', 'stateUnlocked'],
  ])('shows the state %s as %s', async (given, key) => {
    state = given;
    await loadPage('popup');
    expect(element('state').textContent).toBe(key);
    expect(sentOf('status')).toEqual([{ type: 'status', refresh: true }]);
  });

  it.each([
    ['unpaired', true, 'stateUnpaired', 'popupNextUnpaired'],
    ['pairing-invalid', true, 'statePairingInvalid', 'popupNextPairingInvalid'],
    ['locked', false, 'stateNoVault', 'popupNextNoVault'],
    ['locked', true, 'stateLocked', 'popupNextLocked'],
    ['unlocked', true, 'stateUnlocked', 'popupNextUnlocked'],
  ] as const)('names the state %s (initialised %s) like the manage page, with its next step', async (given, initialized, stateKey, nextKey) => {
    fake.runtime.answer = () => ({ ok: true, status: { state: given, distillOrigin: DISTILL, initialized, backoffMs: 0 } });
    await loadPage('popup');
    expect(element('state').textContent).toBe(stateKey);
    expect(element('next-step').textContent).toBe(nextKey);
    expect(element('state-card').dataset['view']).toBe(given === 'locked' && !initialized ? 'no-vault' : given);
  });

  it('offers to unlock only while locked, and to lock and fill only while unlocked', async () => {
    await loadPage('popup');
    expect([shown('unlock-form'), shown('lock'), shown('fill-tab'), shown('manage')]).toEqual([true, false, false, true]);
    state = 'unlocked';
    await loadPage('popup');
    expect([shown('unlock-form'), shown('lock'), shown('fill-tab'), shown('manage')]).toEqual([false, true, true, true]);
    state = 'unpaired';
    await loadPage('popup');
    expect([shown('unlock-form'), shown('lock'), shown('fill-tab'), shown('manage')]).toEqual([false, false, false, true]);
  });

  it('does not offer to unlock a vault that has no password yet', async () => {
    fake.runtime.answer = () => ({ ok: true, status: { state: 'locked', distillOrigin: DISTILL, initialized: false, backoffMs: 0 } });
    await loadPage('popup');
    expect(shown('unlock-form')).toBe(false);
  });

  it('sends the password to unlock, clears the field and shows how long the derivation took', async () => {
    answers['unlock'] = { ok: true, durationMs: 812 };
    await loadPage('popup');
    await type('unlock-password', 'correct horse battery staple');
    state = 'unlocked';
    await press('unlock');
    expect(sentOf('unlock')).toEqual([{ type: 'unlock', password: 'correct horse battery staple' }]);
    expect(element<HTMLInputElement>('unlock-password').value).toBe('');
    expect(element('message').textContent).toBe('unlockDuration:812');
    expect(shown('message')).toBe(true);
    expect(element('state').textContent).toBe('stateUnlocked');
    expect(shown('unlock-form')).toBe(false);
  });

  it('shows the seconds left while unlocking is blocked', async () => {
    answers['unlock'] = { ok: false, error: 'backoff', retryAfterMs: 59_200 };
    await loadPage('popup');
    await type('unlock-password', 'correct horse battery staple');
    await press('unlock');
    expect(element('message').textContent).toBe('unlockBackoff:60');
  });

  it('says that the password was wrong', async () => {
    answers['unlock'] = { ok: false, error: 'wrong-password', retryAfterMs: 0 };
    await loadPage('popup');
    await type('unlock-password', 'not the vault password');
    await press('unlock');
    expect(element('message').textContent).toBe('errorWrongPassword');
    expect(element<HTMLInputElement>('unlock-password').value).toBe('');
  });

  it.each([
    [{ ok: true, outcome: 'filled' }, 'badgeFilled'],
    [{ ok: true, outcome: 'username-only' }, 'badgeFilled'],
    [{ ok: false, outcome: 'locked' }, 'badgeLocked'],
    [{ ok: false, outcome: 'refused' }, 'fillForeignForm'],
    [{ ok: false, outcome: 'no-entry' }, 'fillNoEntry'],
    [{ ok: false, outcome: 'wrong-address' }, 'fillWrongAddress'],
    [{ ok: false, outcome: 'no-form' }, 'fillNoForm'],
    [{ ok: false, outcome: 'not-allowed' }, 'fillNotAllowed'],
    [{ ok: false, outcome: 'constructor' }, 'badgeRefused'],
    [{ ok: false }, 'badgeRefused'],
  ])('says what filling the current tab led to: %j as %s', async (answer, text) => {
    state = 'unlocked';
    answers['fill-active-tab'] = answer;
    await loadPage('popup');
    await press('fill-tab');
    expect(element('message').textContent).toBe(text);
  });

  it('locks, fills the current tab and opens the manage page from its icons', async () => {
    state = 'unlocked';
    answers['fill-active-tab'] = { ok: false, outcome: 'unknown-outcome' };
    await loadPage('popup');
    await press('fill-tab');
    expect(sentOf('fill-active-tab')).toEqual([{ type: 'fill-active-tab' }]);
    expect(element('message').textContent).toBe('badgeRefused');
    await press('manage');
    expect(fake.runtime.optionsPageOpened).toBe(1);
    state = 'locked';
    await press('lock');
    expect(sentOf('lock')).toEqual([{ type: 'lock' }]);
    expect(element('state').textContent).toBe('stateLocked');
  });

  it('gives every command icon a translated tooltip and name', async () => {
    await loadPage('popup');
    for (const [id, key] of [['unlock', 'unlock'], ['lock', 'lock'], ['fill-tab', 'fillTab'], ['manage', 'manage']] as const) {
      expect(element(id).title).toBe(key);
      expect(element(id).getAttribute('aria-label')).toBe(key);
    }
    expect(element<HTMLInputElement>('unlock-password').type).toBe('password');
    expect(element<HTMLInputElement>('unlock-password').autocomplete).toBe('off');
  });

  it('says that something failed when the service worker does not answer, and offers nothing but the manage page', async () => {
    fake.runtime.answer = () => undefined;
    await loadPage('popup');
    expect(element('state').textContent).toBe('');
    expect(element('message').textContent).toBe('errorFailed');
    expect([shown('unlock-form'), shown('lock'), shown('fill-tab'), shown('manage')]).toEqual([false, false, false, true]);
  });
});
