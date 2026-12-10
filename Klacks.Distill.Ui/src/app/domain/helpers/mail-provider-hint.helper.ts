// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Finds the password hint of a mail provider for an IMAP server name: the name is compared in lower case, trimmed and without
 * a trailing dot, for equality (a subdomain or a look-alike name gets no hint). Every help link is passed through safeHttpsUrl
 * with MAIL_HELP_HOSTS, so only an https link to one of those exact hosts is ever returned.
 * @param host - The IMAP server name as typed or stored; null or undefined gives no hint
 */
import { MAIL_HELP_HOSTS, MAIL_PROVIDER_HINTS } from '../constants/mail-provider-hints.constants';
import { MailHelpLink } from '../models/mailboxes/mail-help-link.interface';
import { MailProviderHint } from '../models/mailboxes/mail-provider-hint.interface';
import { safeHttpsUrl } from './safe-https-url.helper';

const TRAILING_DOT = /\.$/;

export function normalisedMailHost(host: string): string {
  return host.trim().toLowerCase().replace(TRAILING_DOT, '');
}

export function mailProviderHint(host: string | null | undefined): MailProviderHint | null {
  if (host === null || host === undefined) return null;
  const name = normalisedMailHost(host);
  if (!Object.hasOwn(MAIL_PROVIDER_HINTS, name)) return null;
  const hint = MAIL_PROVIDER_HINTS[name];
  const links = hint.links.flatMap((link): MailHelpLink[] => {
    const url = safeHttpsUrl(link.url, MAIL_HELP_HOSTS);
    return url === null ? [] : [{ labelKey: link.labelKey, url }];
  });
  return { textKey: hint.textKey, links };
}
