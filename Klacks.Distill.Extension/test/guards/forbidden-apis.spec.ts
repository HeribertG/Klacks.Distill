// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { exists, listFiles, readText } from './project-files';

const FUNCTION_CONSTRUCTOR_NAME = 'Function';
const EVALUATE_NAME = 'eval';
const FORBIDDEN: readonly RegExp[] = [
  /setAccessLevel/,
  /TRUSTED_AND_UNTRUSTED_CONTEXTS/,
  /allFrames/,
  new RegExp(`\\b${EVALUATE_NAME}\\b`),
  new RegExp(`\\b${FUNCTION_CONSTRUCTOR_NAME}\\s*\\(`),
  /\.submit\(/,
  /\.requestSubmit\(/,
  /\.click\(\)/,
  /innerHTML/,
  /outerHTML/,
  /insertAdjacentHTML/,
  /document\.write/,
  /localStorage/,
  /sessionStorage/,
  /world:\s*['"]MAIN['"]/,
  /onMessageExternal/,
  /onConnectExternal/,
  /console\.log/,
];
const MODULE_SYNTAX = /^\s*(import|export)\b/m;
const CONTENT_SCRIPT_SOURCE = 'src/content/distill-page.ts';
const CONTENT_SCRIPT_BUILT = 'dist/content/distill-page.js';
const FILL_FUNCTION_BUILT = 'dist/fill/fill-in-page.js';
const REPLAYED_CLICK = 'link.click();';
const HARDENING_SOURCE = 'src/background/storage-hardening.ts';
const SERVICE_WORKER_SOURCE = 'src/background/service-worker.ts';
const HARDENING_CALL = "chromeApi.storage.local.setAccessLevel({ accessLevel: 'TRUSTED_CONTEXTS' })";
const HARDENING_AT_START = /^void hardenLocalStorage\(chrome\);\r?$/m;
const IMPORT_SYNTAX = /^\s*import\b/m;

describe('forbidden APIs', () => {
  const files = listFiles('src', '.ts');

  it.each(files)('%s uses none of the forbidden APIs', (file) => {
    const allowed = file === CONTENT_SCRIPT_SOURCE ? REPLAYED_CLICK : file === HARDENING_SOURCE ? HARDENING_CALL : null;
    const text = allowed === null ? readText(file) : readText(file).replace(allowed, '');
    expect(FORBIDDEN.filter((pattern) => pattern.test(text)).map(String)).toEqual([]);
  });

  it('allows one access-level call only: local storage is closed to everything but the extension itself, at every worker start', () => {
    expect(files).toContain(HARDENING_SOURCE);
    expect(readText(HARDENING_SOURCE).split(HARDENING_CALL).length - 1).toBe(1);
    expect(readText(HARDENING_SOURCE).split('setAccessLevel').length - 1).toBe(1);
    expect(HARDENING_AT_START.test(readText(SERVICE_WORKER_SOURCE))).toBe(true);
  });

  it('lists the Distill page script among the guarded files', () => {
    expect(files).toContain(CONTENT_SCRIPT_SOURCE);
  });

  it('allows one click only: the Distill page script replays the click it held back, exactly once', () => {
    expect(readText(CONTENT_SCRIPT_SOURCE).split(REPLAYED_CLICK).length - 1).toBe(1);
  });

  it('recognises what it forbids', () => {
    const samples = [
      'chrome.storage.session.setAccessLevel({})',
      "chromeApi.storage.session.setAccessLevel({ accessLevel: 'TRUSTED_CONTEXTS' })",
      "chromeApi.storage.local.setAccessLevel({ accessLevel: 'TRUSTED_AND_UNTRUSTED_CONTEXTS' })",
      "const level = 'TRUSTED_AND_UNTRUSTED_CONTEXTS'",
      'target: { tabId, allFrames: true }',
      `${EVALUATE_NAME} (text)`,
      `new ${FUNCTION_CONSTRUCTOR_NAME}(text)`,
      'form.submit()',
      'form.requestSubmit()',
      'button.click()',
      'element.innerHTML = value',
      "world: 'MAIN'",
      'chrome.runtime.onMessageExternal.addListener(listener)',
      'console.log(password)',
    ];
    for (const sample of samples) expect(FORBIDDEN.some((pattern) => pattern.test(sample))).toBe(true);
    expect(FORBIDDEN.some((pattern) => pattern.test('export async function fillInPage(request: FillRequest)'))).toBe(false);
  });

  it.runIf(exists(CONTENT_SCRIPT_SOURCE))('the Distill page script is a classic script without module syntax', () => {
    expect(MODULE_SYNTAX.test(readText(CONTENT_SCRIPT_SOURCE))).toBe(false);
  });

  it.runIf(exists(CONTENT_SCRIPT_BUILT))('the built Distill page script has no module syntax either', () => {
    expect(MODULE_SYNTAX.test(readText(CONTENT_SCRIPT_BUILT))).toBe(false);
  });

  it.runIf(exists(FILL_FUNCTION_BUILT))('the built fill function imports nothing, so the browser can serialise it', () => {
    expect(IMPORT_SYNTAX.test(readText(FILL_FUNCTION_BUILT))).toBe(false);
  });
});
