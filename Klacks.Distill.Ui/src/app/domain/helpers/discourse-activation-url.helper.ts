// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the activation link of a Discourse authorisation only when it is exactly the link the API builds,
 * "https://<forum>/user-api-key/activate" with an optional "?request=<8 letters, digits, - or _>", on the host of the forum the
 * owner typed (or of the stored account) and nowhere else: https, a host that equals the forum host as the URL parser normalises it,
 * no user name, password, port or fragment. Anything else gives null, so the dialog shows the address as plain text with a warning
 * instead of a link. The API builds the link already; this is the second check in the browser.
 * @param value - The activationUrl of the start answer
 * @param forum - The forum as typed (a host name or an https address of it) or the host of the stored account
 */
import { DiscourseConstants } from '../constants/discourse.constants';

const HTTPS_PROTOCOL = 'https:';
const SCHEME_SEPARATOR = '://';
const NOTHING = '';
const REQUEST_VALUE = /^[-_A-Za-z0-9]{8}$/;

export function safeDiscourseActivationUrl(value: string, forum: string | null): string | null {
  const host = forumHostOf(forum);
  if (host === null) return null;
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== NOTHING || url.password !== NOTHING || url.port !== NOTHING) return null;
  if (url.hash !== NOTHING || url.hostname.toLowerCase() !== host || url.pathname !== DiscourseConstants.ACTIVATION_PATH) return null;
  return requestIsExact(url) ? url.href : null;
}

export function forumHostOf(forum: string | null): string | null {
  const text = forum?.trim() ?? NOTHING;
  if (text === NOTHING) return null;
  try {
    const url = new URL(text.includes(SCHEME_SEPARATOR) ? text : `${HTTPS_PROTOCOL}//${text}`);
    return url.protocol === HTTPS_PROTOCOL && url.hostname !== NOTHING ? url.hostname.toLowerCase() : null;
  } catch {
    return null;
  }
}

function requestIsExact(url: URL): boolean {
  if (url.search === NOTHING) return true;
  const keys = Array.from(url.searchParams.keys());
  const request = url.searchParams.get(DiscourseConstants.REQUEST_PARAMETER);
  return keys.length === 1 && request !== null && REQUEST_VALUE.test(request);
}
