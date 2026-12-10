// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Three checks of a mail server name typed by hand. isPlainHostName accepts only what a host name or an IPv4 address is made
 * of: labels of letters a-z, digits and hyphens (not at the ends) separated by single dots, at most 63 characters per label
 * and 253 in all; everything else (look-alike letters, other dots, invisible characters, # ? % [ ] : / @ and spaces) is
 * refused, so a name with special characters has to be written in its xn-- form. isMicrosoftMailHost tells whether the
 * name is a mail server of Microsoft (compared in lower case, without a trailing dot); a password is never asked for such a
 * mailbox, it signs in through Microsoft. isSameMailHost compares two names the same way (a changed server needs the
 * password typed again).
 * @param host - The mail server name as typed (trimmed by the caller for isPlainHostName; isMicrosoftMailHost trims itself)
 */
import { MailboxLimits } from '../constants/mailbox-limits.constants';

const HOST_LABEL = /^[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?$/;
const LABEL_SEPARATOR = '.';
const MICROSOFT_MAIL_HOSTS: readonly string[] = ['outlook.office365.com', 'outlook.office.com', 'imap-mail.outlook.com', 'smtp.office365.com'];
const MICROSOFT_MAIL_DOMAIN_SUFFIXES: readonly string[] = ['.outlook.com', '.office365.com'];

export function isPlainHostName(host: string): boolean {
  if (host.length === 0 || host.length > MailboxLimits.HOST_NAME_MAX_LENGTH) return false;
  return host.split(LABEL_SEPARATOR).every((label) => label.length <= MailboxLimits.HOST_LABEL_MAX_LENGTH && HOST_LABEL.test(label));
}

export function isMicrosoftMailHost(host: string): boolean {
  const name = normalisedMailHost(host);
  return MICROSOFT_MAIL_HOSTS.includes(name) || MICROSOFT_MAIL_DOMAIN_SUFFIXES.some((suffix) => name.endsWith(suffix));
}

export function isSameMailHost(host: string, otherHost: string): boolean {
  return normalisedMailHost(host) === normalisedMailHost(otherHost);
}

function normalisedMailHost(host: string): string {
  return host.trim().toLowerCase().replace(/\.$/, '');
}
