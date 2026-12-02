// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the address of a Discourse post only when it is exactly the link the API builds, "https://<forum>/p/<post id>", on the
 * host of the account's own forum and nowhere else: https, a host that equals the forum host of the account (as the URL parser
 * normalises it), no user name, password, port, query or fragment, and a post id of 1 to 18 digits without a leading zero. Without
 * the forum host (the account list is not there, or the account is gone) the answer is null, so the button stays away rather than
 * trusting the note's own address. The API builds and checks the address already; this is the second check in the browser.
 * @param value - The openUrl of a note, null when the note has none
 * @param forumHost - The host of the forum as the account list gives it, null when it is not known
 */
const HTTPS_PROTOCOL = 'https:';
const NOTHING = '';
const POST_PATH = /^\/p\/[1-9][0-9]{0,17}$/;

export function safeDiscourseOpenUrl(value: string | null, forumHost: string | null): string | null {
  if (value === null || forumHost === null || forumHost.trim() === NOTHING) return null;
  let url: URL;
  let expected: URL;
  try {
    url = new URL(value);
    expected = new URL(`${HTTPS_PROTOCOL}//${forumHost.trim()}`);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== NOTHING || url.password !== NOTHING || url.port !== NOTHING) return null;
  if (url.search !== NOTHING || url.hash !== NOTHING || expected.pathname !== '/' || expected.port !== NOTHING) return null;
  if (url.hostname.toLowerCase() !== expected.hostname.toLowerCase()) return null;
  return POST_PATH.test(url.pathname) ? url.href : null;
}
