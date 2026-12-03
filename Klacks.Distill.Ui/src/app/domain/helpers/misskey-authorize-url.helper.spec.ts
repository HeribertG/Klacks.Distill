// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safeMisskeyAuthorizeUrl } from './misskey-authorize-url.helper';

const SESSION = '0f1e2d3c-aaaa-4bbb-8ccc-123456789abc';
const QUERY = 'name=Klacks%20Distill%20%28read-only%29&permission=read:notifications,read:chat';
const GOOD = `https://misskey.example/miauth/${SESSION}?${QUERY}`;

describe('safeMisskeyAuthorizeUrl', () => {
  it.each([
    ['the link the API builds', GOOD, 'misskey.example'],
    ['the link with the parentheses not encoded', `https://misskey.example/miauth/${SESSION}?name=Klacks%20Distill%20(read-only)&permission=read%3Anotifications%2Cread%3Achat`, 'misskey.example'],
    ['the link for a server typed as an https address', GOOD, 'https://Misskey.Example/'],
  ])('accepts %s', (_name, value, server) => {
    expect(safeMisskeyAuthorizeUrl(value, server)).toBe(new URL(value).href);
  });

  it.each([
    ['another host', GOOD.replace('misskey.example', 'evil.example')],
    ['http', GOOD.replace('https:', 'http:')],
    ['a port', GOOD.replace('misskey.example', 'misskey.example:8443')],
    ['user info', GOOD.replace('https://', 'https://anna@')],
    ['a fragment', `${GOOD}#x`],
    ['another path', GOOD.replace('/miauth/', '/auth/')],
    ['a session that is no UUID v4', GOOD.replace(SESSION, 'not-a-session')],
    ['an upper-case session', GOOD.replace(SESSION, SESSION.toUpperCase())],
    ['a callback', `${GOOD}&callback=https://evil.example/`],
    ['more permissions', GOOD.replace('read:chat', 'read:chat,write:notes')],
    ['another name', GOOD.replace('read-only', 'full')],
    ['a repeated key', `${GOOD}&permission=read:notifications,read:chat`],
    ['no query', `https://misskey.example/miauth/${SESSION}`],
    ['no address', ''],
    ['no URL', 'not a url'],
  ])('refuses %s', (_name, value) => {
    expect(safeMisskeyAuthorizeUrl(value, 'misskey.example')).toBeNull();
  });

  it('refuses everything without a server', () => {
    expect(safeMisskeyAuthorizeUrl(GOOD, null)).toBeNull();
    expect(safeMisskeyAuthorizeUrl(GOOD, ' ')).toBeNull();
  });
});
