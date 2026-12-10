// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MAIL_HELP_HOSTS, MAIL_PROVIDER_HINTS } from '../constants/mail-provider-hints.constants';
import { mailProviderHint, normalisedMailHost } from './mail-provider-hint.helper';
import { safeHttpsUrl } from './safe-https-url.helper';

const configuredLinks = Object.values(MAIL_PROVIDER_HINTS).flatMap((hint) => hint.links);

describe('mailProviderHint', () => {
  it('knows exactly the nine checked IMAP servers and no Microsoft server', () => {
    expect(Object.keys(MAIL_PROVIDER_HINTS).sort()).toEqual(
      [
        'imap.gmail.com',
        'imap.mail.yahoo.com',
        'imap.mail.me.com',
        'imap.gmx.net',
        'imap.web.de',
        'imap.mail.hostpoint.ch',
        'imappro.zoho.com',
        'mail.infomaniak.com',
        'imaps.bluewin.ch',
      ].sort(),
    );
  });

  it('lets every configured help link pass safeHttpsUrl with the allowed help hosts', () => {
    const refused = configuredLinks.filter((link) => safeHttpsUrl(link.url, MAIL_HELP_HOSTS) === null).map((link) => link.url);

    expect(refused).toEqual([]);
  });

  it('has the host of every link in the allowed list, and no allowed host without a link', () => {
    const linkHosts = new Set(configuredLinks.map((link) => new URL(link.url).hostname));

    expect([...linkHosts].filter((name) => !MAIL_HELP_HOSTS.includes(name))).toEqual([]);
    expect(MAIL_HELP_HOSTS.filter((name) => !linkHosts.has(name))).toEqual([]);
  });

  it('pins the allowed help hosts to exact names, without a wildcard or a leading dot', () => {
    expect(MAIL_HELP_HOSTS.every((name) => /^[a-z0-9.-]+$/.test(name) && !name.startsWith('.') && !name.endsWith('.'))).toBe(true);
  });

  it('gives every link a label key and every hint a text key of the mail-provider texts', () => {
    expect(Object.values(MAIL_PROVIDER_HINTS).every((hint) => hint.textKey.startsWith('mail-provider.hint.'))).toBe(true);
    expect(configuredLinks.every((link) => link.labelKey.startsWith('mail-provider.link.'))).toBe(true);
  });

  it('returns the hint of Gmail with its two links, made safe', () => {
    const hint = mailProviderHint('imap.gmail.com');

    expect(hint?.textKey).toBe('mail-provider.hint.google');
    expect(hint?.links).toEqual([
      { labelKey: 'mail-provider.link.google-app-password-help', url: 'https://support.google.com/accounts/answer/185833' },
      { labelKey: 'mail-provider.link.google-app-passwords', url: 'https://myaccount.google.com/apppasswords' },
    ]);
  });

  it('returns every configured link for every known server', () => {
    for (const [host, hint] of Object.entries(MAIL_PROVIDER_HINTS)) {
      expect(mailProviderHint(host)?.links).toHaveLength(hint.links.length);
    }
  });

  it.each([' IMAP.GMX.NET ', 'imap.gmx.net.', 'Imap.Gmx.Net.'])('compares "%s" in lower case, trimmed and without a trailing dot', (host) => {
    expect(mailProviderHint(host)?.textKey).toBe('mail-provider.hint.gmx');
  });

  it.each(['mail.gmx.net', 'evil.imap.gmail.com', 'imap.gmail.com.evil.ch', 'outlook.office365.com', '', 'toString', '__proto__', 'constructor'])(
    'gives no hint for "%s"',
    (host) => {
      expect(mailProviderHint(host)).toBeNull();
    },
  );

  it('gives no hint without a host', () => {
    expect(mailProviderHint(null)).toBeNull();
    expect(mailProviderHint(undefined)).toBeNull();
  });

  it('normalises a host name', () => {
    expect(normalisedMailHost('  Imap.Web.De. ')).toBe('imap.web.de');
  });
});
