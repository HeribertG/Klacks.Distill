// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the URL only when it is an absolute https address whose host is exactly one of the allowed hosts, without a user
 * name, password or own port, so a link built from a server answer can never become a javascript: or data: link or lead
 * to a look-alike page. The host is compared as the URL parser normalises it (lower case, full-width and ideographic dots
 * turned into dots), for equality: a subdomain, a host with a trailing dot and a longer name that merely ends in an allowed
 * one are all refused.
 * @param value - URL text from an API answer
 * @param allowedHosts - The exact host names the link may point to, in lower case
 */
const HTTPS_PROTOCOL = 'https:';

export function safeHttpsUrl(value: string, allowedHosts: readonly string[]): string | null {
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== '' || url.password !== '' || url.port !== '') return null;
  return allowedHosts.includes(url.hostname.toLowerCase()) ? url.href : null;
}
