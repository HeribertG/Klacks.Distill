// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { hostPattern, isExactOrigin, toDistillOrigin, toServiceOrigin } from '../../src/origin/origin-rules.js';

describe('toServiceOrigin', () => {
  it.each([
    ['https://www.instagram.com/accounts/login/?next=x', 'https://www.instagram.com'],
    ['https://Instagram.COM', 'https://instagram.com'],
    ['https://instagram.com:443/', 'https://instagram.com'],
    ['https://instagram.com:8443/', 'https://instagram.com:8443'],
    ['https://bücher.example/login', 'https://xn--bcher-kva.example'],
  ])('%s gives %s', (url, origin) => {
    expect(toServiceOrigin(url)).toBe(origin);
  });

  it.each([
    'http://instagram.com',
    'https://user:pw@instagram.com',
    'https://user@instagram.com',
    'javascript:alert(1)',
    'data:text/html,x',
    'file:///c:/x',
    'chrome-extension://abc/',
    'ftp://x',
    'blob:https://instagram.com/1',
    'about:blank',
    '',
    'not a url',
    'instagram.com',
    'https://*.instagram.com/accounts/login/',
    'https://*/login',
    'https://www.*.com/',
  ])('%j gives nothing', (url) => {
    expect(toServiceOrigin(url)).toBeNull();
  });
});

describe('isExactOrigin', () => {
  const expected = 'https://www.instagram.com';

  it('accepts any address on exactly the stored origin', () => {
    expect(isExactOrigin('https://www.instagram.com/x', expected)).toBe(true);
    expect(isExactOrigin('https://www.instagram.com:443/accounts/login/#top', expected)).toBe(true);
  });

  it.each([
    'https://instagram.com/x',
    'https://m.www.instagram.com/',
    'https://www.instagram.com.evil.example/',
    'https://evil.example/https://www.instagram.com',
    'https://www.instagram.com@evil.example/',
    'http://www.instagram.com/',
    'https://www.instagram.com:444/',
    'about:blank',
    'not a url',
    '',
  ])('refuses %j (no parent, sibling, suffix or other scheme and port)', (url) => {
    expect(isExactOrigin(url, expected)).toBe(false);
  });

  it('never matches when nothing is expected', () => {
    expect(isExactOrigin('not a url', 'null')).toBe(false);
    expect(isExactOrigin('about:blank', 'null')).toBe(false);
  });
});

describe('toDistillOrigin', () => {
  it.each([
    ['https://distill.example.ch/x', 'https://distill.example.ch'],
    ['http://127.0.0.1:5080/settings', 'http://127.0.0.1:5080'],
    ['http://localhost:5080', 'http://localhost:5080'],
    ['https://localhost:5081/', 'https://localhost:5081'],
  ])('%s gives %s', (url, origin) => {
    expect(toDistillOrigin(url)).toBe(origin);
  });

  it.each([
    'http://192.168.1.5:5080',
    'http://distill.example.ch',
    'http://localhost.evil.example:5080',
    'http://127.0.0.1.evil.example',
    'https://owner:pw@distill.example.ch',
    'http://owner@localhost:5080',
    'ftp://localhost',
    'not a url',
    '',
    'https://*.example.ch',
    'https://*/',
    'http://*/',
  ])('%j gives nothing', (url) => {
    expect(toDistillOrigin(url)).toBeNull();
  });
});

describe('hostPattern', () => {
  it('asks for exactly one host and ignores the port, as browser match patterns do', () => {
    expect(hostPattern('https://www.instagram.com')).toBe('https://www.instagram.com/*');
    expect(hostPattern('http://127.0.0.1:5080')).toBe('http://127.0.0.1/*');
    expect(hostPattern('http://localhost:5080')).toBe('http://localhost/*');
    expect(hostPattern('https://distill.example.ch:8443')).toBe('https://distill.example.ch/*');
  });

  it('never contains a wildcard host', () => {
    expect(hostPattern('https://www.instagram.com')).not.toContain('*.');
    expect(hostPattern('https://www.instagram.com')).not.toContain('://*');
  });

  it.each(['https://*.instagram.com', 'https://*', 'http://*', 'not an origin'])('refuses to build a pattern from %s', (origin) => {
    expect(() => hostPattern(origin)).toThrow();
  });
});
