// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the address of a Misskey note or chat message only when it is exactly a link the API builds,
 * "https://<server>/notes/<id>" or "https://<server>/chat/messages/<id>", on the host of the account's own server and nowhere else:
 * https, a host that equals the server host of the account (as the URL parser normalises it), no user name, password, port, query or
 * fragment, and an id of 10 to 26 ASCII letters and digits. Without the server host (the account list is not there, or the account is
 * gone) the answer is null, so the button stays away rather than trusting the note's own address. The API builds and checks the
 * address already; this is the second check in the browser.
 * @param value - The openUrl of a note, null when the note has none
 * @param serverHost - The host of the server as the account list gives it, null when it is not known
 */
const HTTPS_PROTOCOL = 'https:';
const NOTHING = '';
const ROOT_PATH = '/';
const ITEM_PATH = /^\/(?:notes|chat\/messages)\/[0-9A-Za-z]{10,26}$/;

export function safeMisskeyOpenUrl(value: string | null, serverHost: string | null): string | null {
  if (value === null || serverHost === null || serverHost.trim() === NOTHING) return null;
  let url: URL;
  let expected: URL;
  try {
    url = new URL(value);
    expected = new URL(`${HTTPS_PROTOCOL}//${serverHost.trim()}`);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== NOTHING || url.password !== NOTHING || url.port !== NOTHING) return null;
  if (url.search !== NOTHING || url.hash !== NOTHING || expected.pathname !== ROOT_PATH || expected.port !== NOTHING) return null;
  if (url.hostname.toLowerCase() !== expected.hostname.toLowerCase()) return null;
  return ITEM_PATH.test(url.pathname) ? url.href : null;
}
