// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import {
  ERROR_TEXT_KEYS,
  FAILED_TEXT_KEY,
  MANAGE_NEXT_TEXT_KEYS,
  MANAGE_TEXT_KEYS,
  OUTCOME_TEXT_KEYS,
  POPUP_NEXT_TEXT_KEYS,
  REFUSED_OUTCOME_TEXT_KEY,
  SERVICE_TEXT_PREFIX,
  STATE_TEXT_KEYS,
} from '../../src/pages/page-texts.js';
import { LOGIN_PRESETS } from '../../src/shared/login-presets.js';
import { VAULT_SERVICE_KEYS } from '../../src/shared/vault-service-keys.js';
import { listFiles, readBytes, readText } from './project-files';

const MANIFEST_FILE = 'static/manifest.json';
const LOCALES = ['de', 'en', 'fr', 'it'];
const FORBIDDEN_KEYS = ['host_permissions', 'externally_connectable', 'web_accessible_resources', 'content_scripts'];
const MANIFEST_MESSAGE = /__MSG_([A-Za-z0-9_]+)__/g;
const CODE_MESSAGE = /getMessage\(\s*'([A-Za-z0-9_]+)'/g;
const PAGE_MESSAGE = /data-i18n(?:-[a-z]+)?="([A-Za-z0-9_]+)"/g;

const ICONS = { '16': 'icons/icon-16.png', '32': 'icons/icon-32.png', '48': 'icons/icon-48.png', '128': 'icons/icon-128.png' };
const PNG_SIGNATURE = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
const PNG_WIDTH_OFFSET = 16;
const PNG_HEIGHT_OFFSET = 20;

const SUBSTITUTED_KEYS = ['unlockDuration', 'unlockBackoff', 'editEntry', 'entrySaved', 'entryDeleted', 'deleteQuestion'];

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
    expect(manifest['action']).toEqual({ default_popup: 'pages/popup.html', default_title: '__MSG_extName__', default_icon: ICONS });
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

describe('icons', () => {
  it('shows the Distill icon in the toolbar and on the extensions page, in every planned size', () => {
    expect(manifest['icons']).toEqual(ICONS);
  });

  it.each(Object.entries(ICONS))('has a PNG of %s pixels at %s', (size, file) => {
    const bytes = readBytes(`static/${file}`);
    const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
    expect(Array.from(bytes.subarray(0, PNG_SIGNATURE.length))).toEqual(PNG_SIGNATURE);
    expect([view.getUint32(PNG_WIDTH_OFFSET), view.getUint32(PNG_HEIGHT_OFFSET)]).toEqual([Number(size), Number(size)]);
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

  it('holds a label for every service key, and no label for anything else', () => {
    const labels = english.filter((key) => key.startsWith(SERVICE_TEXT_PREFIX));
    expect(labels).toEqual(VAULT_SERVICE_KEYS.map((key) => `${SERVICE_TEXT_PREFIX}${key}`).sort());
  });

  it('holds every text the pages pick at run time for a state or a refusal', () => {
    const picked = [
      ...Object.values(STATE_TEXT_KEYS),
      ...Object.values(MANAGE_NEXT_TEXT_KEYS),
      ...Object.values(POPUP_NEXT_TEXT_KEYS),
      ...Object.values(MANAGE_TEXT_KEYS),
      ...Object.values(OUTCOME_TEXT_KEYS),
      REFUSED_OUTCOME_TEXT_KEY,
      ...Object.values(ERROR_TEXT_KEYS),
      FAILED_TEXT_KEY,
    ];
    expect(picked.filter((key) => !english.includes(key))).toEqual([]);
  });

  it('names the place of every substituted number or service in every language', () => {
    for (const locale of LOCALES) {
      const messages = JSON.parse(readText(`static/_locales/${locale}/messages.json`)) as Record<string, { message: string }>;
      for (const key of SUBSTITUTED_KEYS) expect(messages[key]?.message).toContain('$1');
    }
  });
});

describe('login suggestions', () => {
  it('exist only for known services and are HTTPS addresses that survive the origin rules unchanged', () => {
    for (const [serviceKey, address] of Object.entries(LOGIN_PRESETS)) {
      expect(VAULT_SERVICE_KEYS).toContain(serviceKey);
      expect(new URL(address).href).toBe(address);
      expect(new URL(address).protocol).toBe('https:');
    }
    expect(Object.keys(LOGIN_PRESETS).sort()).toEqual(['discord', 'github', 'hackernews', 'instagram']);
  });
});
