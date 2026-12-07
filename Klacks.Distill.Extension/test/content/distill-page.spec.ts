// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import type { FakeChrome } from '../fakes/fake-chrome.js';
import { installFakeChrome, removeFakeChrome } from '../fakes/fake-chrome.js';
import { trustedClick } from '../fakes/trusted-click.js';

const ENTRY_ID = '3f2504e0-4f89-41d3-9a0c-0305e82c3301';
const ATTRIBUTE = 'data-distill-vault-entry';
const BRIDGE_SCRIPT: string = '../../src/content/distill-page.js';

let fake: FakeChrome;
let pageListener: ReturnType<typeof vi.fn<(event: Event) => void>>;

function control(entryId: string | null): HTMLButtonElement {
  const card = document.createElement('article');
  const button = document.createElement('button');
  const icon = document.createElement('span');
  if (entryId !== null) button.setAttribute(ATTRIBUTE, entryId);
  button.append(icon);
  card.append(button);
  document.body.append(card);
  pageListener = vi.fn();
  button.addEventListener('click', pageListener);
  return button;
}

beforeAll(async () => {
  installFakeChrome();
  await import(BRIDGE_SCRIPT);
});

beforeEach(() => {
  fake = installFakeChrome();
});

afterEach(() => {
  document.body.replaceChildren();
  removeFakeChrome();
});

describe('Distill page bridge', () => {
  it('1. ignores clicks made by the page itself and leaves them to the page', () => {
    const button = control(ENTRY_ID);
    button.click();
    const scripted = new MouseEvent('click', { bubbles: true, cancelable: true });
    button.dispatchEvent(scripted);
    expect(fake.runtime.sent).toEqual([]);
    expect(scripted.defaultPrevented).toBe(false);
    expect(pageListener).toHaveBeenCalledTimes(2);
  });

  it('2. sends the entry id, and nothing else, after a real click and stops the click', () => {
    const button = control(ENTRY_ID);
    const event = trustedClick(button);
    expect(event.isTrusted).toBe(true);
    expect(fake.runtime.sent).toEqual([{ type: 'open-entry', entryId: ENTRY_ID }]);
    expect(event.defaultPrevented).toBe(true);
    expect(pageListener).not.toHaveBeenCalled();
  });

  it('2. takes the closest control when the click lands on a child of it', () => {
    const button = control(ENTRY_ID);
    trustedClick(button.firstElementChild ?? button);
    expect(fake.runtime.sent).toEqual([{ type: 'open-entry', entryId: ENTRY_ID }]);
  });

  it.each([
    ['a path', '../x'],
    ['a script address', 'javascript:x'],
    ['an id that is one character too long', `${ENTRY_ID}0`],
    ['an id with a line break', `${ENTRY_ID}\n`],
    ['an id inside other text', `x ${ENTRY_ID}`],
    ['an empty value', ''],
  ])('3. sends nothing for %s and leaves the click to the page', (_name, value) => {
    const button = control(value);
    const event = trustedClick(button);
    expect(fake.runtime.sent).toEqual([]);
    expect(event.defaultPrevented).toBe(false);
    expect(pageListener).toHaveBeenCalledTimes(1);
  });

  it('4. sends nothing for a real click outside such a control', () => {
    control(ENTRY_ID);
    const other = control(null);
    const event = trustedClick(other);
    trustedClick(document.body);
    expect(fake.runtime.sent).toEqual([]);
    expect(event.defaultPrevented).toBe(false);
  });
});
