// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isMicrosoftMailHost, isPlainHostName, isSameMailHost } from './mail-host.helper';

describe('isPlainHostName', () => {
  it.each([
    'imap.example.org',
    'IMAP.Example.ORG',
    'a',
    'localhost',
    '192.168.1.5',
    'xn--ggle-55da.com',
    'imap-mail.example.org',
    'a1.b2.c3.example',
    `${'a'.repeat(63)}.org`,
    `${'a'.repeat(63)}.${'b'.repeat(63)}.${'c'.repeat(63)}.${'d'.repeat(61)}`,
  ])('accepts %s', (host) => {
    expect(isPlainHostName(host)).toBe(true);
  });

  it.each([
    ['nothing', ''],
    ['a space inside', 'imap example.org'],
    ['a space at the end', 'imap.example.org '],
    ['a tab', 'imap.example.org\t'],
    ['a line break', 'imap.example.org\n'],
    ['two dots in a row', 'imap..example.org'],
    ['a leading dot', '.example.org'],
    ['a trailing dot', 'example.org.'],
    ['a label that starts with a hyphen', '-a.example.org'],
    ['a label that ends with a hyphen', 'a-.example.org'],
    ['an underscore', 'imap_x.example.org'],
    ['a scheme', 'https://imap.example.org'],
    ['a port', 'imap.example.org:993'],
    ['a path', 'imap.example.org/path'],
    ['a backslash', 'imap\\example.org'],
    ['a user name part', 'user@imap.example.org'],
    ['a fragment sign', 'imap.example.org#evil'],
    ['a query sign', 'imap.example.org?x=1'],
    ['a percent sign', 'imap%2eexample.org'],
    ['an encoded NUL', 'imap.example.org%00'],
    ['a NUL', 'imap.example.org\u0000'],
    ['brackets of an IPv6 literal', '[::1]'],
    ['brackets around a name', '[imap.example.org]'],
    ['an umlaut', 'imap.bücher.example'],
    ['Cyrillic look-alike letters', 'gооgle.com'],
    ['an ideographic full stop', 'imap。example。org'],
    ['a full-width full stop', 'imap．example.org'],
    ['a zero-width space', 'imap.example\u200B.org'],
    ['a right-to-left override', 'imap.\u202Eexample.org'],
    ['a label of 64 characters', `${'a'.repeat(64)}.org`],
    ['a name of 254 characters', `${'a'.repeat(63)}.${'b'.repeat(63)}.${'c'.repeat(63)}.${'d'.repeat(62)}`],
  ])('refuses a name with %s', (_description, host) => {
    expect(isPlainHostName(host)).toBe(false);
  });
});

describe('isMicrosoftMailHost', () => {
  it.each([
    'outlook.office365.com',
    'outlook.office.com',
    'imap-mail.outlook.com',
    'smtp.office365.com',
    'x.outlook.com',
    'a.b.office365.com',
    'OUTLOOK.OFFICE365.COM',
    'Outlook.Office.Com',
    '  outlook.office365.com  ',
    'outlook.office365.com.',
  ])('recognises %j as a Microsoft mailbox server', (host) => {
    expect(isMicrosoftMailHost(host)).toBe(true);
  });

  it.each([
    'imap.example.org',
    'imap.gmx.net',
    'evil-outlook.com',
    'myoutlook.com',
    'notoffice365.com',
    'outlook.com.evil.example',
    'office365.com.evil.example',
    'imap.outlook.com.example',
    'outlook.office.com.example',
    'microsoft.com',
    '',
  ])('does not take %j for a Microsoft mailbox server', (host) => {
    expect(isMicrosoftMailHost(host)).toBe(false);
  });
});

describe('isSameMailHost', () => {
  it.each([
    ['imap.example.org', 'imap.example.org'],
    ['IMAP.Example.org', ' imap.example.org '],
    ['imap.example.org.', 'imap.example.org'],
  ])('takes %j and %j for the same server', (host, otherHost) => {
    expect(isSameMailHost(host, otherHost)).toBe(true);
  });

  it.each([
    ['imap.example.org', 'imap.example.org.evil.example'],
    ['imap.example.org', 'mail.example.org'],
    ['imap.example.org', ''],
  ])('takes %j and %j for different servers', (host, otherHost) => {
    expect(isSameMailHost(host, otherHost)).toBe(false);
  });
});
