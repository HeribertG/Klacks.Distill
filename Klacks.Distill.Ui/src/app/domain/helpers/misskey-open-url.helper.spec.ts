// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safeMisskeyOpenUrl } from './misskey-open-url.helper';

describe('safeMisskeyOpenUrl', () => {
  it.each([
    ['a note', 'https://misskey.example/notes/9abcdef012'],
    ['a chat message', 'https://misskey.example/chat/messages/0123456789ABCDEFghijklmnop'],
  ])('accepts the link of %s on the account own server', (_name, value) => {
    expect(safeMisskeyOpenUrl(value, 'misskey.example')).toBe(value);
  });

  it.each([
    ['another host', 'https://evil.example/notes/9abcdef012'],
    ['http', 'http://misskey.example/notes/9abcdef012'],
    ['a port', 'https://misskey.example:8443/notes/9abcdef012'],
    ['user info', 'https://anna@misskey.example/notes/9abcdef012'],
    ['a query', 'https://misskey.example/notes/9abcdef012?x=1'],
    ['a fragment', 'https://misskey.example/notes/9abcdef012#x'],
    ['an id that is too short', 'https://misskey.example/notes/abc'],
    ['an id that is too long', `https://misskey.example/notes/${'a'.repeat(27)}`],
    ['an id with other characters', 'https://misskey.example/notes/9abcdef01-'],
    ['another path', 'https://misskey.example/users/9abcdef012'],
    ['an extra segment', 'https://misskey.example/notes/9abcdef012/x'],
  ])('refuses %s', (_name, value) => {
    expect(safeMisskeyOpenUrl(value, 'misskey.example')).toBeNull();
  });

  it('refuses everything without the host of the account or without an address', () => {
    expect(safeMisskeyOpenUrl('https://misskey.example/notes/9abcdef012', null)).toBeNull();
    expect(safeMisskeyOpenUrl(null, 'misskey.example')).toBeNull();
  });
});
