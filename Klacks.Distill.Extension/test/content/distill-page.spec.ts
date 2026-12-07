// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { OPEN_DECISION_MAX_MS } from '../../src/shared/limits.js';
import type { FakeChrome } from '../fakes/fake-chrome.js';
import { installFakeChrome, removeFakeChrome, settle } from '../fakes/fake-chrome.js';
import { trustedClick } from '../fakes/trusted-click.js';

const ATTRIBUTE = 'data-distill-vault-service';
const BRIDGE_SCRIPT: string = '../../src/content/distill-page.js';
const TARGET_URL = 'https://www.instagram.com/p/abc/';
const REPLAY_AFTER_MS = 3_500;

let fake: FakeChrome;
let pageClicks: boolean[];

function link(serviceKey: string | null, href: string | null = TARGET_URL): HTMLAnchorElement {
  const anchor = document.createElement('a');
  const icon = document.createElement('span');
  if (href !== null) anchor.setAttribute('href', href);
  anchor.setAttribute('target', '_blank');
  anchor.setAttribute('rel', 'noopener noreferrer');
  if (serviceKey !== null) anchor.setAttribute(ATTRIBUTE, serviceKey);
  anchor.append(icon);
  document.body.append(anchor);
  anchor.addEventListener('click', (event) => {
    pageClicks.push(event.isTrusted);
    event.preventDefault();
  });
  return anchor;
}

beforeAll(async () => {
  installFakeChrome();
  await import(BRIDGE_SCRIPT);
});

beforeEach(() => {
  fake = installFakeChrome();
  pageClicks = [];
});

afterEach(() => {
  vi.useRealTimers();
  document.body.replaceChildren();
  removeFakeChrome();
});

describe('Distill page bridge', () => {
  it('1. ignores clicks made by the page itself and leaves them to the page', () => {
    const anchor = link('instagram');
    anchor.click();
    anchor.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));
    expect(fake.runtime.sent).toEqual([]);
    expect(pageClicks).toEqual([false, false]);
  });

  it('2. after a real click proposes the service key and the link address, and holds the click back', async () => {
    fake.runtime.answer = () => ({ handled: true });
    const anchor = link('instagram');
    const event = trustedClick(anchor);
    expect(event.isTrusted).toBe(true);
    expect(fake.runtime.sent).toEqual([{ type: 'open-entry', serviceKey: 'instagram', url: TARGET_URL }]);
    expect(event.defaultPrevented).toBe(true);
    await settle();
    expect(pageClicks).toEqual([]);
  });

  it('2. takes the closest link when the click lands on a child of it', () => {
    fake.runtime.answer = () => ({ handled: true });
    const anchor = link('instagram');
    trustedClick(anchor.firstElementChild ?? anchor);
    expect(fake.runtime.sent).toEqual([{ type: 'open-entry', serviceKey: 'instagram', url: TARGET_URL }]);
  });

  it.each([
    ['says it did not open the link', (): unknown => ({ handled: false })],
    ['gives no answer', (): unknown => undefined],
    ['answers with something else', (): unknown => ({ handled: 'yes', ok: true })],
    ['fails', (): unknown => Promise.reject(new Error('Could not establish connection'))],
  ])('3. lets the link open as usual, once, when the extension %s', async (_name, answer) => {
    fake.runtime.answer = answer;
    const anchor = link('instagram');
    const event = trustedClick(anchor);
    expect(event.defaultPrevented).toBe(true);
    expect(pageClicks).toEqual([]);
    await settle();
    expect(pageClicks).toEqual([false]);
    expect(fake.runtime.sent.length).toBe(1);
  });

  it('3. does not hold the click back at all when the extension cannot be reached', () => {
    fake.runtime.sendMessage = () => {
      throw new Error('Extension context invalidated.');
    };
    const anchor = link('instagram');
    trustedClick(anchor);
    expect(pageClicks).toEqual([true]);
  });

  it('3. lets the link open as usual when the extension never answers, later than the extension may still open it', async () => {
    expect(OPEN_DECISION_MAX_MS).toBeLessThan(REPLAY_AFTER_MS);
    vi.useFakeTimers();
    fake.runtime.answer = () => new Promise(() => undefined);
    const anchor = link('instagram');
    trustedClick(anchor);
    await vi.advanceTimersByTimeAsync(REPLAY_AFTER_MS - 1);
    expect(pageClicks).toEqual([]);
    await vi.advanceTimersByTimeAsync(1);
    expect(pageClicks).toEqual([false]);
    await vi.advanceTimersByTimeAsync(60_000);
    expect(pageClicks).toEqual([false]);
  });

  it('3. opens the link only once when a late answer follows the waiting time', async () => {
    vi.useFakeTimers();
    let answerLate: (value: unknown) => void = () => undefined;
    fake.runtime.answer = () => new Promise((resolve) => (answerLate = resolve));
    trustedClick(link('instagram'));
    await vi.advanceTimersByTimeAsync(REPLAY_AFTER_MS);
    answerLate({ handled: false });
    await vi.advanceTimersByTimeAsync(10);
    expect(pageClicks).toEqual([false]);
  });

  it.each([
    ['a service key in capitals', 'Instagram', TARGET_URL],
    ['a service key with other characters', 'insta gram', TARGET_URL],
    ['an empty service key', '', TARGET_URL],
    ['a plain http link', 'instagram', 'http://www.instagram.com/p/abc/'],
    ['a script link', 'instagram', 'javascript:alert(1)'],
    ['an app link', 'instagram', 'tg://user?id=1'],
    ['a mail link', 'instagram', 'mailto:owner@example.ch'],
    ['no link address', 'instagram', null],
    ['an overlong link', 'instagram', `https://www.instagram.com/${'x'.repeat(2_048)}`],
  ])('4. sends nothing for %s and leaves the click to the page', (_name, serviceKey, href) => {
    const anchor = link(serviceKey, href);
    trustedClick(anchor);
    expect(fake.runtime.sent).toEqual([]);
    expect(pageClicks).toEqual([true]);
  });

  it('4. sends nothing for a real click outside such a link, or on a control that is not a link', () => {
    link('instagram');
    const other = link(null);
    trustedClick(other);
    trustedClick(document.body);
    const button = document.createElement('button');
    button.setAttribute(ATTRIBUTE, 'instagram');
    document.body.append(button);
    trustedClick(button);
    expect(fake.runtime.sent).toEqual([]);
    expect(pageClicks).toEqual([true]);
  });

  it.each([
    ['the control key', { ctrlKey: true }],
    ['the command key', { metaKey: true }],
    ['the shift key', { shiftKey: true }],
    ['the alt key', { altKey: true }],
    ['another mouse button', { button: 1 }],
  ])('4. leaves a real click with %s to the browser', (_name, init) => {
    const anchor = link('instagram');
    trustedClick(anchor, init);
    expect(fake.runtime.sent).toEqual([]);
    expect(pageClicks).toEqual([true]);
  });
});
