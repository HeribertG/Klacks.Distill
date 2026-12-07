// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import type { Pairing } from '../../src/background/pairing.interface.js';
import { classifySender } from '../../src/background/sender-classifier.js';

const RUNTIME_ID = 'abcdefghijklmnopabcdefghijklmnop';
const OTHER_ID = 'ponmlkjihgfedcbaponmlkjihgfedcba';
const EXTENSION_ORIGIN = `chrome-extension://${RUNTIME_ID}`;
const pairing: Pairing = {
  distillOrigin: 'http://127.0.0.1:5080',
  deviceId: '7c9e6679-7425-40de-944b-e07fc1f90ae7',
  token: 'distill_vault_0123456789abcdef',
  invalid: false,
};
const distillSender = { id: RUNTIME_ID, tab: { id: 7 }, frameId: 0, origin: pairing.distillOrigin, url: `${pairing.distillOrigin}/notes` };

function classify(sender: object, withPairing: Pairing | null = pairing): string {
  return classifySender(sender as chrome.runtime.MessageSender, withPairing, RUNTIME_ID);
}

describe('classifySender', () => {
  it('1. recognises the extension\'s own pages, in a tab or in the popup', () => {
    expect(classify({ id: RUNTIME_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/manage.html` })).toBe('extension-page');
    expect(classify({ id: RUNTIME_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/manage.html`, tab: { id: 3 }, frameId: 0 })).toBe('extension-page');
    expect(classify({ id: RUNTIME_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/popup.html` }, null)).toBe('extension-page');
    expect(classify({ id: RUNTIME_ID, url: `${EXTENSION_ORIGIN}/pages/popup.html` })).toBe('extension-page');
  });

  it('2. recognises the top frame of the paired Distill page', () => {
    expect(classify(distillSender)).toBe('distill-page');
    expect(classify({ ...distillSender, origin: undefined })).toBe('distill-page');
    expect(classify({ ...distillSender, url: undefined })).toBe('distill-page');
  });

  it.each([
    ['a subframe', { ...distillSender, frameId: 2 }],
    ['no frame id', { ...distillSender, frameId: undefined }],
    ['no tab', { ...distillSender, tab: undefined }],
    ['a foreign origin', { ...distillSender, origin: 'https://evil.example', url: 'https://evil.example/notes' }],
    ['another port of the same host', { ...distillSender, origin: 'http://127.0.0.1:3000', url: 'http://127.0.0.1:3000/notes' }],
    ['the other local host name', { ...distillSender, origin: 'http://localhost:5080', url: 'http://localhost:5080/notes' }],
    ['an origin and an address that disagree', { ...distillSender, url: 'https://evil.example/notes' }],
    ['an address that only starts like Distill', { ...distillSender, origin: undefined, url: 'http://127.0.0.1:5080.evil.example/notes' }],
    ['neither origin nor address', { ...distillSender, origin: undefined, url: undefined }],
    ['an opaque origin', { ...distillSender, origin: 'null', url: 'about:blank' }],
    ['another extension', { ...distillSender, id: OTHER_ID }],
    ['no extension id', { ...distillSender, id: undefined }],
  ])('3. treats %s as unknown', (_name, sender) => {
    expect(classify(sender)).toBe('unknown');
  });

  it('3. treats the Distill page as unknown without a pairing or with a refused one', () => {
    expect(classify(distillSender, null)).toBe('unknown');
    expect(classify(distillSender, { ...pairing, invalid: true })).toBe('unknown');
  });

  it('never takes a web page or another extension for an extension page', () => {
    expect(classify({ id: OTHER_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/manage.html` })).toBe('unknown');
    expect(classify({ id: RUNTIME_ID, origin: `chrome-extension://${OTHER_ID}`, url: `chrome-extension://${OTHER_ID}/x.html` })).toBe('unknown');
    expect(classify({ id: RUNTIME_ID, origin: 'https://evil.example', url: `${EXTENSION_ORIGIN}/pages/manage.html` })).toBe('unknown');
    expect(classify({ id: RUNTIME_ID, origin: EXTENSION_ORIGIN, url: `${EXTENSION_ORIGIN}/pages/manage.html`, tab: { id: 3 }, frameId: 4 })).toBe('unknown');
    expect(classify({ id: RUNTIME_ID })).toBe('unknown');
  });
});
