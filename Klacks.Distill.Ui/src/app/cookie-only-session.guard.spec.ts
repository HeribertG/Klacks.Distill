// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the cookie-only session: the session lives in the HttpOnly cookie of the API. Production code never sets an
 * Authorization header, never names a token, never touches sessionStorage, IndexedDB or document.cookie, and uses
 * localStorage only in the preference store, whose eleven keys are the language, the theme, the "seen until" timestamp of the dashboard,
 * the chosen microphone, the speech pause, the switch for speech interruption, the offset of the assistant bar, whether it is folded, and the
 * marker that the note language was aligned with the UI language, the number of the opening of the start greeting used last, and the ids of the opened explanations.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { StorageKeys } from './domain/constants/storage-keys.constants';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const PREFERENCE_STORE = 'src/app/infrastructure/storage/preference-storage.service.ts';
const ALLOWED_STORAGE_KEYS: readonly string[] = ['distill.language', 'distill.theme', 'distill.notesSeenUntilUtc', 'distill.audio-input-device', 'distill.speech-pause-ms', 'distill.barge-in', 'distill.assistant-bar-offset', 'distill.assistant-bar-collapsed', 'distill.noteLanguageAligned', 'distill.greetingVariant', 'distill.expandedExplanations'];

const FORBIDDEN: readonly { name: string; pattern: RegExp }[] = [
  { name: 'Authorization header', pattern: /['"`]Authorization['"`]\s*[:,)]|\bAuthorization\s*:/ },
  { name: 'Bearer scheme', pattern: /['"`]Bearer\s/ },
  { name: 'token name', pattern: /\b(?:access|refresh|id|auth|session|bearer)[_-]?token\b/i },
  { name: 'sessionStorage', pattern: /\bsessionStorage\b/ },
  { name: 'IndexedDB', pattern: /\bindexedDB\b/ },
  { name: 'document.cookie', pattern: /\bdocument\s*\.\s*cookie\b/ },
];
const MASTODON_FILE = /mastodon/i;
const TOKEN_NAME = 'token name';
const LOCAL_STORAGE = /\blocalStorage\b/;

const toPosix = (value: string): string => value.split('\\').join('/');
const isProductionTypeScript = (path: string): boolean =>
  path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts') && !path.endsWith('.d.ts') &&
  !toPosix(path).includes('/testing/');

function findForbidden(source: string, path = ''): string[] {
  return FORBIDDEN.filter(({ name, pattern }) => !(name === TOKEN_NAME && MASTODON_FILE.test(path)) && pattern.test(source)).map(({ name }) => name);
}

describe('cookie-only session', () => {
  const files = collectFiles(join(UI_ROOT, 'src'), isProductionTypeScript, BUILD_OUTPUT_FOLDERS).map((file) => ({
    path: toPosix(relative(UI_ROOT, file)),
    source: readFileSync(file, 'utf8'),
  }));

  describe('rule', () => {
    it('flags a bearer header, token names, session storage, IndexedDB and document.cookie', () => {
      expect(findForbidden('headers: { Authorization: `Bearer ${t}` }')).toEqual(['Authorization header', 'Bearer scheme']);
      expect(findForbidden("headers.set('Authorization', v)")).toEqual(['Authorization header']);
      expect(findForbidden('const accessToken = x;')).toEqual(['token name']);
      expect(findForbidden("store('refresh_token', v)")).toEqual(['token name']);
      expect(findForbidden('sessionStorage.setItem(k, v)')).toEqual(['sessionStorage']);
      expect(findForbidden('window.indexedDB.open(n)')).toEqual(['IndexedDB']);
      expect(findForbidden('const c = document.cookie;')).toEqual(['document.cookie']);
    });

    it('does not flag the session service, the request header or the device user code', () => {
      expect(findForbidden('this.session.markSignedOut();')).toEqual([]);
      expect(findForbidden("headers: { 'X-Distill-Request': '1' }")).toEqual([]);
      expect(findForbidden("readonly userCode = signal('');")).toEqual([]);
    });

    it('lets only a Mastodon file name the access token of a Mastodon instance (the field of its API), nothing else', () => {
      expect(findForbidden('const body = { accessToken: key };', 'src/app/infrastructure/api/data-mastodon-accounts.service.ts')).toEqual([]);
      expect(findForbidden('const body = { accessToken: key };', 'src/app/application/session/session.service.ts')).toEqual(['token name']);
      expect(findForbidden("headers.set('Authorization', v)", 'src/app/application/mastodon/mastodon.service.ts')).toEqual(['Authorization header']);
      expect(findForbidden('sessionStorage.setItem(k, v)', 'src/app/application/mastodon/mastodon.service.ts')).toEqual(['sessionStorage']);
    });
  });

  it('scans the app', () => {
    expect(files.map((file) => file.path)).toContain(KNOWN_FILE);
  });

  it('never sets an Authorization header, names a token or touches other browser storage', () => {
    const offenders = files
      .map((file) => ({ path: file.path, found: findForbidden(file.source, file.path) }))
      .filter((file) => file.found.length > 0)
      .map((file) => `${file.path}: ${file.found.join(', ')}`);
    expect(offenders).toEqual([]);
  });

  it('uses localStorage only in the preference store', () => {
    const offenders = files
      .filter((file) => file.path !== PREFERENCE_STORE && LOCAL_STORAGE.test(file.source))
      .map((file) => file.path);
    expect(offenders).toEqual([]);
  });

  it('stores only the language, the theme, the seen-until timestamp and the chosen microphone', () => {
    expect(Object.values(StorageKeys).sort()).toEqual([...ALLOWED_STORAGE_KEYS].sort());
  });
});
