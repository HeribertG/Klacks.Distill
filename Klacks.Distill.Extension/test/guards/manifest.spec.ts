// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { listFiles, readText } from './project-files';

const MANIFEST_FILE = 'static/manifest.json';
const LOCALES = ['de', 'en', 'fr', 'it'];
const FORBIDDEN_KEYS = ['host_permissions', 'externally_connectable', 'web_accessible_resources', 'content_scripts'];
const MANIFEST_MESSAGE = /__MSG_([A-Za-z0-9_]+)__/g;
const CODE_MESSAGE = /getMessage\(\s*'([A-Za-z0-9_]+)'/g;
const PAGE_MESSAGE = /data-i18n(?:-[a-z]+)?="([A-Za-z0-9_]+)"/g;

const manifest = JSON.parse(readText(MANIFEST_FILE)) as Record<string, unknown>;

function messageKeys(locale: string): string[] {
  const messages = JSON.parse(readText(`static/_locales/${locale}/messages.json`)) as Record<string, { message?: unknown }>;
  for (const entry of Object.values(messages)) expect(typeof entry.message === 'string' && entry.message.length > 0).toBe(true);
  return Object.keys(messages).sort();
}

function captured(pattern: RegExp, text: string): string[] {
  return [...text.matchAll(pattern)].map((match) => match[1] ?? '');
}

describe('manifest', () => {
  it('is a Manifest V3 extension for Chrome 120 or newer', () => {
    expect(manifest['manifest_version']).toBe(3);
    expect(manifest['minimum_chrome_version']).toBe('120');
    expect(manifest['default_locale']).toBe('en');
    expect(manifest['name']).toBe('__MSG_extName__');
    expect(manifest['description']).toBe('__MSG_extDescription__');
  });

  it('asks for exactly the planned permissions and for no host up front', () => {
    expect(manifest['permissions']).toEqual(['storage', 'alarms', 'idle', 'scripting', 'webNavigation', 'activeTab']);
    expect(manifest['optional_host_permissions']).toEqual(['https://*/*', 'http://localhost/*', 'http://127.0.0.1/*']);
    expect(JSON.stringify(manifest)).not.toContain('<all_urls>');
    for (const key of FORBIDDEN_KEYS) expect(Object.keys(manifest)).not.toContain(key);
  });

  it('runs a module service worker, a popup and an options page', () => {
    expect(manifest['background']).toEqual({ service_worker: 'background/service-worker.js', type: 'module' });
    expect(manifest['action']).toEqual({ default_popup: 'pages/popup.html', default_title: '__MSG_extName__' });
    expect(manifest['options_page']).toBe('pages/manage.html');
    expect(manifest['commands']).toEqual({
      'fill-current-tab': { suggested_key: { default: 'Alt+Shift+L' }, description: '__MSG_commandFill__' },
    });
  });

  it('keeps the strict content security policy of the extension pages', () => {
    expect(manifest['content_security_policy']).toEqual({
      extension_pages: "script-src 'self'; object-src 'none'; base-uri 'none'",
    });
  });
});

describe('translations', () => {
  const english = messageKeys('en');

  it.each(LOCALES)('%s has the same keys as English', (locale) => {
    expect(messageKeys(locale)).toEqual(english);
  });

  it('holds every key the manifest, the code and the pages name', () => {
    const used = [
      ...captured(MANIFEST_MESSAGE, readText(MANIFEST_FILE)),
      ...listFiles('src', '.ts').flatMap((file) => captured(CODE_MESSAGE, readText(file))),
      ...listFiles('static/pages', '.html').flatMap((file) => captured(PAGE_MESSAGE, readText(file))),
    ];
    expect(used.length).toBeGreaterThan(0);
    expect([...new Set(used)].filter((key) => !english.includes(key))).toEqual([]);
  });
});
