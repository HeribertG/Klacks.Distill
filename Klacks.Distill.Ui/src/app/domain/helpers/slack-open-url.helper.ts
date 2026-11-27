// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the address of a message in Slack only when it is an absolute https address on a host below slack.com (the
 * workspace address "<workspace>.slack.com" or an Enterprise Grid address "<workspace>.enterprise.slack.com"), without a
 * user name, password or own port; anything else gives null, and the page then shows no open link. The API builds and
 * checks the address already; this is the second check in the browser. The host is compared as the URL parser normalises it
 * (lower case, international names in punycode), and every label before ".slack.com" must be a plain host label, so a
 * look-alike such as "slack.com.evil.example", "evilslack.com", a host with a trailing dot or bare "slack.com" is refused.
 * @param value - The openUrl of a note, null when the note has none
 */
const HTTPS_PROTOCOL = 'https:';
const SLACK_HOST_SUFFIX = '.slack.com';
const HOST_SEPARATOR = '.';
const HOST_LABEL = /^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$/;

export function safeSlackOpenUrl(value: string | null): string | null {
  if (value === null) return null;
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== '' || url.password !== '' || url.port !== '') return null;
  const host = url.hostname.toLowerCase();
  if (!host.endsWith(SLACK_HOST_SUFFIX)) return null;
  const labels = host.slice(0, host.length - SLACK_HOST_SUFFIX.length).split(HOST_SEPARATOR);
  return labels.every((label) => HOST_LABEL.test(label)) ? url.href : null;
}
