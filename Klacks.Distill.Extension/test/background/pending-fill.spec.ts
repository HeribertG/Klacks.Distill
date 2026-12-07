// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import type { NavigationEvent } from '../../src/background/navigation-event.interface.js';
import { afterFill, decideOnNavigation } from '../../src/background/pending-fill.js';
import type { PendingFillState } from '../../src/background/pending-fill-state.interface.js';

const NOW = 1_800_000_000_000;
const LOGIN_ORIGIN = 'https://www.instagram.com';
const SITE_ORIGIN = 'https://help.instagram.com';
const LOGIN_URL = 'https://www.instagram.com/accounts/login/';
const pending: PendingFillState = {
  tabId: 100,
  entryId: '3f2504e0-4f89-41d3-9a0c-0305e82c3301',
  loginOrigin: LOGIN_ORIGIN,
  loginPath: '/accounts/login/',
  allowedOrigins: [LOGIN_ORIGIN, SITE_ORIGIN],
  deadline: NOW + 60_000,
  stage: 'full',
};
const domReady: NavigationEvent = { phase: 'dom-ready', tabId: 100, frameId: 0, url: LOGIN_URL, documentId: 'DOC1' };
const committed: NavigationEvent = { ...domReady, phase: 'committed' };

describe('decideOnNavigation', () => {
  it('1. ignores another tab and every subframe, even on the login origin', () => {
    expect(decideOnNavigation(pending, { ...domReady, tabId: 101 }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...committed, tabId: 101, url: 'https://evil.example/' }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...domReady, frameId: 1 }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...domReady, frameId: 7 }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...committed, frameId: 3, url: 'https://evil.example/' }, NOW)).toEqual({ kind: 'ignore' });
  });

  it('2. waits at commit on the login origin and tries that document when it is ready', () => {
    expect(decideOnNavigation(pending, committed, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, domReady, NOW)).toEqual({ kind: 'fill', documentId: 'DOC1', mode: 'full' });
    expect(decideOnNavigation(pending, domReady, NOW + 60_000)).toEqual({ kind: 'fill', documentId: 'DOC1', mode: 'full' });
    expect(decideOnNavigation(pending, { ...domReady, url: `${LOGIN_URL}?next=%2Fp%2Fabc%2F#top` }, NOW)).toEqual({ kind: 'fill', documentId: 'DOC1', mode: 'full' });
  });

  it.each([
    'https://www.instagram.com/p/abc/',
    'https://www.instagram.com/',
    'https://www.instagram.com/accounts/login',
    'https://www.instagram.com/accounts/login/two/',
    'https://www.instagram.com/Accounts/Login/',
    'https://www.instagram.com/x?next=/accounts/login/',
  ])('2. keeps waiting on %s: the first fill happens only on the path of the stored login address', (url) => {
    expect(decideOnNavigation(pending, { ...committed, url }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...domReady, url }, NOW)).toEqual({ kind: 'ignore' });
  });

  it('2. keeps waiting on a site of the service that is not the login origin, and never fills there', () => {
    const url = 'https://help.instagram.com/article/1';
    expect(decideOnNavigation(pending, { ...committed, url }, NOW)).toEqual({ kind: 'ignore' });
    expect(decideOnNavigation(pending, { ...domReady, url }, NOW)).toEqual({ kind: 'ignore' });
  });

  it.each([
    'https://evil.example/',
    'https://instagram.com/',
    'http://www.instagram.com/',
    'http://help.instagram.com/',
    'https://www.instagram.com.evil.example/accounts/login/',
    'https://www.instagram.com:444/',
    'https://sub.help.instagram.com/',
    'about:blank',
    'chrome-error://chromewebdata/',
  ])('3. aborts when the top frame goes to %s, outside the sites of the service', (url) => {
    expect(decideOnNavigation(pending, { ...committed, url }, NOW)).toEqual({ kind: 'abort', reason: 'origin-mismatch' });
    expect(decideOnNavigation(pending, { ...domReady, url }, NOW)).toEqual({ kind: 'abort', reason: 'origin-mismatch' });
  });

  it('3. never fills on the login origin when the stored set does not hold it', () => {
    const broken = { ...pending, allowedOrigins: [SITE_ORIGIN] };
    expect(decideOnNavigation(broken, domReady, NOW)).toEqual({ kind: 'abort', reason: 'origin-mismatch' });
  });

  it('4. aborts after the deadline in both phases', () => {
    expect(decideOnNavigation(pending, committed, NOW + 60_001)).toEqual({ kind: 'abort', reason: 'timeout' });
    expect(decideOnNavigation(pending, domReady, NOW + 60_001)).toEqual({ kind: 'abort', reason: 'timeout' });
  });

  it('5. fills only the password in the second step of a two-step login', () => {
    expect(decideOnNavigation({ ...pending, stage: 'password-only' }, domReady, NOW)).toEqual({ kind: 'fill', documentId: 'DOC1', mode: 'password-only' });
  });

  it('5. takes the password step on any path of the login origin, never on another site of the service', () => {
    const second = { ...pending, stage: 'password-only' as const };
    const elsewhere = { ...domReady, url: 'https://www.instagram.com/challenge/password/' };
    expect(decideOnNavigation(second, elsewhere, NOW)).toEqual({ kind: 'fill', documentId: 'DOC1', mode: 'password-only' });
    expect(decideOnNavigation(second, { ...domReady, url: 'https://help.instagram.com/accounts/login/' }, NOW)).toEqual({ kind: 'ignore' });
  });
});

describe('afterFill', () => {
  it('6. ends after a fill or a refusal', () => {
    expect(afterFill(pending, 'filled', NOW)).toBeNull();
    expect(afterFill(pending, 'refused', NOW)).toBeNull();
    expect(afterFill({ ...pending, stage: 'password-only' }, 'filled', NOW)).toBeNull();
    expect(afterFill({ ...pending, stage: 'password-only' }, 'username-only', NOW)).toBeNull();
  });

  it('6. waits once more for the password after a username-only first step', () => {
    expect(afterFill(pending, 'username-only', NOW + 5_000)).toEqual({ ...pending, stage: 'password-only', deadline: NOW + 65_000 });
  });

  it('6. keeps waiting, with the same deadline, on a page without a login form', () => {
    expect(afterFill(pending, 'no-form', NOW + 5_000)).toEqual(pending);
    const passwordStep: PendingFillState = { ...pending, stage: 'password-only' };
    expect(afterFill(passwordStep, 'no-form', NOW + 5_000)).toEqual(passwordStep);
  });
});
