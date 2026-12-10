// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a mail provider wants as the password of a mail program, by the exact IMAP server name in lower case: an i18n key for the
 * sentence and the help pages of the provider. The facts and the addresses were checked on the providers' own pages on
 * 2026-12-10. MAIL_HELP_HOSTS are the exact hosts a help link may point to; a link to any other host is never shown. A
 * Microsoft mailbox is missing on purpose: it signs in through Microsoft and never has a password in Distill.
 */
import { MailProviderHint } from '../models/mailboxes/mail-provider-hint.interface';

export const MAIL_HELP_HOSTS: readonly string[] = [
  'support.google.com',
  'myaccount.google.com',
  'help.yahoo.com',
  'support.apple.com',
  'account.apple.com',
  'hilfe.gmx.net',
  'hilfe.web.de',
  'support.hostpoint.ch',
  'www.zoho.com',
  'www.infomaniak.com',
  'www.swisscom.ch',
];

export const MAIL_PROVIDER_HINTS: Readonly<Record<string, MailProviderHint>> = {
  'imap.gmail.com': {
    textKey: 'mail-provider.hint.google',
    links: [
      { labelKey: 'mail-provider.link.google-app-password-help', url: 'https://support.google.com/accounts/answer/185833' },
      { labelKey: 'mail-provider.link.google-app-passwords', url: 'https://myaccount.google.com/apppasswords' },
    ],
  },
  'imap.mail.yahoo.com': {
    textKey: 'mail-provider.hint.yahoo',
    links: [
      { labelKey: 'mail-provider.link.yahoo-app-password', url: 'https://help.yahoo.com/kb/SLN15241.html' },
      { labelKey: 'mail-provider.link.yahoo-imap', url: 'https://help.yahoo.com/kb/SLN4075.html' },
    ],
  },
  'imap.mail.me.com': {
    textKey: 'mail-provider.hint.icloud',
    links: [
      { labelKey: 'mail-provider.link.apple-app-password', url: 'https://support.apple.com/en-us/102654' },
      { labelKey: 'mail-provider.link.apple-account', url: 'https://account.apple.com' },
    ],
  },
  'imap.gmx.net': {
    textKey: 'mail-provider.hint.gmx',
    links: [
      { labelKey: 'mail-provider.link.gmx-imap', url: 'https://hilfe.gmx.net/pop-imap/einschalten.html' },
      { labelKey: 'mail-provider.link.gmx-app-password', url: 'https://hilfe.gmx.net/sicherheit/2fa/anwendungsspezifisches-passwort.html' },
    ],
  },
  'imap.web.de': {
    textKey: 'mail-provider.hint.web-de',
    links: [
      { labelKey: 'mail-provider.link.web-de-imap', url: 'https://hilfe.web.de/pop-imap/einschalten.html' },
      { labelKey: 'mail-provider.link.web-de-app-password', url: 'https://hilfe.web.de/sicherheit/2fa/anwendungsspezifisches-passwort.html' },
    ],
  },
  'imap.mail.hostpoint.ch': {
    textKey: 'mail-provider.hint.hostpoint',
    links: [
      {
        labelKey: 'mail-provider.link.hostpoint-settings',
        url: 'https://support.hostpoint.ch/en/technical/e-mail/frequently-asked-questions/e-mail-settings-at-a-glance',
      },
    ],
  },
  'imappro.zoho.com': {
    textKey: 'mail-provider.hint.zoho',
    links: [{ labelKey: 'mail-provider.link.zoho-imap', url: 'https://www.zoho.com/mail/help/imap-access.html' }],
  },
  'mail.infomaniak.com': {
    textKey: 'mail-provider.hint.infomaniak',
    links: [
      {
        labelKey: 'mail-provider.link.infomaniak-mail-apps',
        url: 'https://www.infomaniak.com/en/support/faq/2427/sync-your-emails-across-all-your-devices',
      },
    ],
  },
  'imaps.bluewin.ch': {
    textKey: 'mail-provider.hint.bluewin',
    links: [{ labelKey: 'mail-provider.link.bluewin-setup', url: 'https://www.swisscom.ch/en/residential/help/e-mail/setup.html' }],
  },
};
