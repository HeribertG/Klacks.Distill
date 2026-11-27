// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the two language files: the same keys, no empty text, the same placeholders per key, German without "ß" and
 * without the formal address, and every key written in the code exists. Keys are always written out in full in code
 * (never built from pieces), so this scan sees all of them.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const KEY_PREFIXES: readonly string[] = [
  'app', 'common', 'errors', 'footer', 'header', 'language', 'nav', 'pagination', 'password-input',
  'setup', 'login', 'change-password', 'notes', 'note-kind', 'mailboxes', 'mailbox-add', 'device-code',
  'mailbox-password', 'connection-test', 'last-error', 'messages', 'ai-settings', 'run', 'counters', 'search', 'theme', 'profile',
];
const PLACEHOLDER = /\{\{\s*([A-Za-z0-9_]+)\s*\}\}/g;
const QUOTED = /(['"`])([a-z][a-z0-9-]*(?:\.[a-z0-9-]+)+)\1/g;
const FORMAL_ADDRESS = /\b(?:Sie|Ihnen|Ihr|Ihre|Ihren|Ihrem|Ihrer|Ihres)\b/;

type Catalogue = Record<string, unknown>;

const toPosix = (value: string): string => value.split('\\').join('/');
const load = (language: string): Catalogue =>
  JSON.parse(readFileSync(join(UI_ROOT, 'src', 'assets', 'i18n', `${language}.json`), 'utf8')) as Catalogue;
const placeholders = (text: string): string[] => [...text.matchAll(PLACEHOLDER)].map((match) => match[1]).sort();

export function keysInSource(source: string): string[] {
  return [...source.matchAll(QUOTED)]
    .map((match) => match[2])
    .filter((key) => KEY_PREFIXES.includes(key.split('.')[0]));
}

describe('i18n catalogue', () => {
  const de = load('de');
  const en = load('en');

  describe('rule', () => {
    it('finds full keys with a known prefix in templates and code, not file names or other dotted strings', () => {
      expect(keysInSource(`{{ 'notes.title' | translate }} this.translate.instant("errors.generic")`)).toEqual([
        'notes.title',
        'errors.generic',
      ]);
      expect(keysInSource(`import x from './a.service'; const url = 'api.example.com';`)).toEqual([]);
    });

    it('extracts placeholders and recognises the formal address', () => {
      expect(placeholders('Noch {{seconds}} s, Code {{ code }}')).toEqual(['code', 'seconds']);
      expect(FORMAL_ADDRESS.test('Bitte geben Sie das Passwort ein')).toBe(true);
      expect(FORMAL_ADDRESS.test('Gib dein Passwort ein')).toBe(false);
    });
  });

  it('has the same keys in German and English', () => {
    expect(Object.keys(de).sort()).toEqual(Object.keys(en).sort());
  });

  it('keeps the keys sorted, so a diff stays readable', () => {
    for (const catalogue of [de, en]) {
      const keys = Object.keys(catalogue);
      expect(keys).toEqual([...keys].sort());
    }
  });

  it('has a non-empty text for every key and the same placeholders in both languages', () => {
    const problems = Object.keys(en).flatMap((key) => {
      const english = en[key];
      const german = de[key];
      if (typeof english !== 'string' || typeof german !== 'string' || english.trim() === '' || german.trim() === '') {
        return [`${key}: empty or not a text`];
      }
      return placeholders(english).join() === placeholders(german).join() ? [] : [`${key}: placeholders differ`];
    });
    expect(problems).toEqual([]);
  });

  it('writes German in Swiss spelling and with du', () => {
    const problems = Object.entries(de)
      .filter(([, text]) => typeof text === 'string' && (text.includes('ß') || FORMAL_ADDRESS.test(text)))
      .map(([key]) => key);
    expect(problems).toEqual([]);
  });

  it('knows every key the code uses', () => {
    const files = collectFiles(
      join(UI_ROOT, 'src', 'app'),
      (path) => (path.endsWith('.ts') || path.endsWith('.html')) && !path.endsWith('.spec.ts'),
      BUILD_OUTPUT_FOLDERS,
    );
    expect(files.map((file) => toPosix(relative(UI_ROOT, file)))).toContain(KNOWN_FILE);
    const missing = files.flatMap((file) =>
      keysInSource(readFileSync(file, 'utf8'))
        .filter((key) => !(key in en))
        .map((key) => `${toPosix(relative(UI_ROOT, file))}: ${key}`),
    );
    expect(missing).toEqual([]);
  });
});
