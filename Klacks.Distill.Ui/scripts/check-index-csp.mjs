// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fails the build when the built index.html would break the API's Content-Security-Policy (script-src 'self': no inline
 * script, no inline event handler). Argument: path of the index file (default: the API's wwwroot/index.html). Run with
 * --self-test to prove that every rule detects its problem.
 */
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const DEFAULT_INDEX_PATH = join(HERE, '..', '..', 'Klacks.Distill.Api', 'wwwroot', 'index.html');
const INDEX_PATH = process.argv.slice(2).find((argument) => !argument.startsWith('--')) ?? DEFAULT_INDEX_PATH;
const RULES = [
  { name: 'inline <script> without src', pattern: /<script(?![^>]*\ssrc=)[^>]*>/i },
  { name: 'inline event handler attribute', pattern: /<[^>]+\son[a-z]+\s*=/i },
  { name: 'javascript: URL', pattern: /javascript:/i },
];

export function findCspProblems(html) {
  return RULES.filter((rule) => rule.pattern.test(html)).map((rule) => rule.name);
}

function selfTest() {
  const clean = '<html><head><link rel="stylesheet" href="styles.css"><script src="main.js" type="module"></script></head></html>';
  const cases = [
    ['<script>alert(1)</script>', 'inline <script> without src'],
    ['<link rel="stylesheet" href="s.css" media="print" onload="this.media=\'all\'">', 'inline event handler attribute'],
    ['<a href="javascript:void(0)">x</a>', 'javascript: URL'],
  ];
  const failures = [];
  if (findCspProblems(clean).length > 0) failures.push('a clean index was flagged');
  for (const [html, expected] of cases) {
    if (!findCspProblems(html).includes(expected)) failures.push(`not detected: ${expected}`);
  }
  if (failures.length > 0) {
    console.error(`check-index-csp self-test failed:\n${failures.join('\n')}`);
    process.exit(1);
  }
  console.log('check-index-csp self-test passed');
}

if (process.argv.includes('--self-test')) {
  selfTest();
} else {
  const problems = findCspProblems(readFileSync(INDEX_PATH, 'utf8'));
  if (problems.length > 0) {
    console.error(`${INDEX_PATH} breaks the Content-Security-Policy: ${problems.join(', ')}`);
    process.exit(1);
  }
  console.log('index.html passes the CSP check');
}
