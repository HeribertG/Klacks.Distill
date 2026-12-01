// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { mastodonInstanceErrorKey } from './mastodon-instance.helper';

describe('mastodonInstanceErrorKey', () => {
  it.each([
    'mastodon.example',
    'Mastodon.Example',
    '  mastodon.social  ',
    'https://mastodon.example',
    'https://mastodon.example/',
    'HTTPS://mastodon.example/',
    'social.example.org',
    'xn--bcher-kva.example',
    'my-instance.example.co.uk',
  ])('accepts %j', (text) => {
    expect(mastodonInstanceErrorKey(text)).toBeNull();
  });

  it.each([
    ['', 'empty'],
    ['   ', 'empty'],
    ['https://', 'empty'],
    ['http://mastodon.example', 'scheme'],
    ['ftp://mastodon.example', 'scheme'],
    ['javascript:alert(1)', 'scheme'],
    ['mailto:anna@mastodon.example', 'scheme'],
    ['mastodon.example:8443', 'port'],
    ['mastodon.example:443', 'port'],
    ['https://mastodon.example:443', 'port'],
    ['https://mastodon.example:8443/', 'port'],
    ['https://mastodon.example/web', 'extra'],
    ['https://mastodon.example//', 'extra'],
    ['mastodon.example/path', 'extra'],
    ['https://mastodon.example?x=1', 'extra'],
    ['https://mastodon.example#top', 'extra'],
    ['https://anna@mastodon.example', 'extra'],
    ['https://anna:secret@mastodon.example', 'extra'],
    ['anna@mastodon.example', 'extra'],
    ['192.168.1.10', 'ip'],
    ['10.0.0.1', 'ip'],
    ['127.0.0.1', 'ip'],
    ['https://8.8.8.8', 'ip'],
    ['2130706433', 'ip'],
    ['0x7f.0.0.1', 'ip'],
    ['[::1]', 'ip'],
    ['https://[2001:db8::1]/', 'ip'],
    ['localhost', 'single-label'],
    ['mastodon', 'single-label'],
    ['mastodon.local', 'reserved'],
    ['mastodon.localhost', 'reserved'],
    ['mastodon.internal', 'reserved'],
    ['mastodon.lan', 'reserved'],
    ['mastodon.home.arpa', 'reserved'],
    ['mastodon.test', 'reserved'],
    ['mastodon.invalid', 'reserved'],
    ['https://MASTODON.LOCAL/', 'reserved'],
    ['mastodon..example', 'invalid'],
    ['.mastodon.example', 'invalid'],
    ['mastodon.example.', 'invalid'],
    ['mast odon.example', 'invalid'],
    ['mastodon.example\\evil', 'invalid'],
    ['mast"odon.example', 'invalid'],
  ])('refuses %j with the sentence "%s"', (text, kind) => {
    expect(mastodonInstanceErrorKey(text)).toBe(`mastodon-add.error.instance-${kind}`);
  });

  it('refuses a text of more than 300 characters', () => {
    expect(mastodonInstanceErrorKey(`${'a'.repeat(300)}.example`)).toBe('mastodon-add.error.instance-invalid');
  });

  it('never repeats the text in the key', () => {
    expect(mastodonInstanceErrorKey('secret-host:1')).not.toContain('secret');
  });
});
