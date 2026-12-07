// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { exists, listFiles, readText } from './project-files';

const FUNCTION_CONSTRUCTOR_NAME = 'Function';
const EVALUATE_NAME = 'eval';
const FORBIDDEN: readonly RegExp[] = [
  /setAccessLevel/,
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
const IMPORT_SYNTAX = /^\s*import\b/m;

describe('forbidden APIs', () => {
  const files = listFiles('src', '.ts');

  it.each(files)('%s uses none of the forbidden APIs', (file) => {
    const text = readText(file);
    expect(FORBIDDEN.filter((pattern) => pattern.test(text)).map(String)).toEqual([]);
  });

  it('recognises what it forbids', () => {
    const samples = [
      'chrome.storage.session.setAccessLevel({})',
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
