// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the URL only when it is an absolute https address on one of the allowed domains (the domain itself or a
 * subdomain of it), without a user name, password or own port, so a link built from a server answer can never become a
 * javascript: or data: link or lead to a look-alike page.
 * @param value - URL text from an API answer
 * @param allowedDomains - Domains the link may point to, each written with a leading dot (".microsoft.com" allows
 * microsoft.com and www.microsoft.com, not evilmicrosoft.com)
 */
const HTTPS_PROTOCOL = 'https:';
const DOMAIN_SEPARATOR = '.';

const isAllowedHost = (hostname: string, allowedDomains: readonly string[]): boolean =>
  allowedDomains.some((domain) => `${DOMAIN_SEPARATOR}${hostname}`.endsWith(domain));

export function safeHttpsUrl(value: string, allowedDomains: readonly string[]): string | null {
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== '' || url.password !== '' || url.port !== '') return null;
  return isAllowedHost(url.hostname, allowedDomains) ? url.href : null;
}
