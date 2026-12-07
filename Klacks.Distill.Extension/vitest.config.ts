// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Vitest setup of the vault extension: logic and cryptography run in Node (WebCrypto built in); the in-page fill, the Distill page
 * bridge and the extension pages run in jsdom.
 */
import { defineConfig } from 'vitest/config';

const DOM_SPECS = ['test/fill/**/*.spec.ts', 'test/content/**/*.spec.ts', 'test/pages/**/*.spec.ts'];
const DOM_PAGE_URL = 'https://www.instagram.com/accounts/login/';
const TEST_TIMEOUT_MS = 20_000;

export default defineConfig({
  test: {
    testTimeout: TEST_TIMEOUT_MS,
    projects: [
      { test: { name: 'node', environment: 'node', include: ['test/**/*.spec.ts'], exclude: DOM_SPECS, testTimeout: TEST_TIMEOUT_MS } },
      {
        test: {
          name: 'dom',
          environment: 'jsdom',
          environmentOptions: { jsdom: { url: DOM_PAGE_URL } },
          include: DOM_SPECS,
          testTimeout: TEST_TIMEOUT_MS,
        },
      },
    ],
  },
});
