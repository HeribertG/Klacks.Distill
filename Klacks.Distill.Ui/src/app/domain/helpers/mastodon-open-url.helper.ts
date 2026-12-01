// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the address of a Mastodon post only when it is exactly the link the API builds, "https://<instance>/web/statuses/<id>",
 * on the host of the account's own instance and nowhere else: https, a host that equals the instance host of the account (as the
 * URL parser normalises it), no user name, password, port, query or fragment, and a status id of 1 to 24 digits. Without the
 * instance host (the account list is not there, or the account is gone) the answer is null, so the button stays away rather
 * than trusting the note's own address. The API builds and checks the address already; this is the second check in the browser.
 * The route /web/statuses/<id> is not proven to open a post on every instance; nothing in the page promises that it does.
 * @param value - The openUrl of a note, null when the note has none
 * @param instanceHost - The host of the instance as the account list gives it, null when it is not known
 */
const HTTPS_PROTOCOL = 'https:';
const NOTHING = '';
const STATUS_PATH = /^\/web\/statuses\/[0-9]{1,24}$/;

export function safeMastodonOpenUrl(value: string | null, instanceHost: string | null): string | null {
  if (value === null || instanceHost === null || instanceHost.trim() === NOTHING) return null;
  let url: URL;
  let expected: URL;
  try {
    url = new URL(value);
    expected = new URL(`${HTTPS_PROTOCOL}//${instanceHost.trim()}`);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== NOTHING || url.password !== NOTHING || url.port !== NOTHING) return null;
  if (url.search !== NOTHING || url.hash !== NOTHING || expected.pathname !== '/' || expected.port !== NOTHING) return null;
  if (url.hostname.toLowerCase() !== expected.hostname.toLowerCase()) return null;
  return STATUS_PATH.test(url.pathname) ? url.href : null;
}
