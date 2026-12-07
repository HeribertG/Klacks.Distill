// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import type { NavigationEvent } from '../../src/background/navigation-event.interface.js';
import { afterFill, decideOnNavigation } from '../../src/background/pending-fill.js';
import type { PendingFillState } from '../../src/background/pending-fill-state.interface.js';

const NOW = 1_800_000_000_000;
const ORIGIN = 'https://www.instagram.com';
const LOGIN_URL = 'https://www.instagram.com/accounts/login/';
const pending: PendingFillState = {
  tabId: 100,
  expectedOrigin: ORIGIN,
  entryId: '3f2504e0-4f89-41d3-9a0c-0305e82c3301',
  deadline: NOW + 60_000,
  stage: 'full',
};
const domReady: NavigationEvent = { phase: 'dom-ready', tabId: 100, frameId: 0, url: LOGIN_URL, documentId: 'DOC1' };
const committed: NavigationEvent = { ...domReady, phase: 'committed' };

describe('decideOnNavigation', () => {
  it('1. ignores another tab and every subframe, even on the exact origin', () => {
    expect(decideOnNavigation(pending, { ...domReady, tabId: 101 }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...committed, tabId: 101, url: 'https://evil.example/' }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...domReady, frameId: 1 }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...domReady, frameId: 7 }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...committed, frameId: 3, url: 'https://evil.example/' }, NOW)).toEqual({ kind: 'ignore' });
  });

  it('2. waits at commit on the exact origin and fills that document when it is ready', () => {
    expect(decideOnNavigation(pending, committed, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, domReady, NOW)).toEqual({ kind: 'fill', documentId: 'DOC1', mode: 'full' });
    expect(decideOnNavigation(pending, domReady, NOW + 60_000)).toEqual({ kind: 'fill', documentId: 'DOC1', mode: 'full' });
  });

  it.each([
    'https://evil.example/',
    'https://instagram.com/',
    'http://www.instagram.com/',
    'https://www.instagram.com.evil.example/accounts/login/',
    'https://www.instagram.com:444/',
    'about:blank',
    'chrome-error://chromewebdata/',
  ])('3. aborts when the top frame goes to %s', (url) => {
    expect(decideOnNavigation(pending, { ...committed, url }, NOW)).toEqual({ kind: 'abort', reason: 'origin-mismatch' });
    expect(decideOnNavigation(pending, { ...domReady, url }, NOW)).toEqual({ kind: 'abort', reason: 'origin-mismatch' });
  });

  it('4. aborts after the deadline in both phases', () => {
    expect(decideOnNavigation(pending, committed, NOW + 60_001)).toEqual({ kind: 'abort', reason: 'timeout' });
    expect(decideOnNavigation(pending, domReady, NOW + 60_001)).toEqual({ kind: 'abort', reason: 'timeout' });
  });

  it('5. fills only the password in the second step of a two-step login', () => {
    expect(decideOnNavigation({ ...pending, stage: 'password-only' }, domReady, NOW)).toEqual({ kind: 'fill', documentId: 'DOC1', mode: 'password-only' });
  });
});

describe('afterFill', () => {
  it('6. ends after a fill, and waits once more only after a username-only first step', () => {
    expect(afterFill(pending, 'filled', NOW)).toBeNull();
    expect(afterFill(pending, 'no-form', NOW)).toBeNull();
    expect(afterFill(pending, 'refused', NOW)).toBeNull();
    expect(afterFill(pending, 'username-only', NOW + 5_000)).toEqual({ ...pending, stage: 'password-only', deadline: NOW + 65_000 });
    expect(afterFill({ ...pending, stage: 'password-only' }, 'username-only', NOW)).toBeNull();
    expect(afterFill({ ...pending, stage: 'password-only' }, 'filled', NOW)).toBeNull();
  });
});
