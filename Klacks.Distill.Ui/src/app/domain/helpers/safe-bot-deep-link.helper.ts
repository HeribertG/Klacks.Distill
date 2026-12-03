// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the address that opens the owner's bot with the pairing code only when it is exactly "https://t.me/<bot name>?start=<code>":
 * https, the host t.me as the URL parser normalises it, no user name, password, port or fragment, a bot name of 5 to 32 letters,
 * digits and underscores, and a query that holds the one parameter "start" with a code of letters, digits, "_" and "-". Anything
 * else gives null, and the page then shows no link. The API builds the address already; this is the second check in the browser.
 * The address holds the one-time code, so it is only ever shown as the target of the link, never as text, title or toast.
 * @param value - The deepLink of a started pairing
 */
const HTTPS_PROTOCOL = 'https:';
const TELEGRAM_HOST = 't.me';
const NOTHING = '';
const BOT_PATH = /^\/[A-Za-z0-9_]{5,32}$/;
const START_QUERY = /^\?start=[A-Za-z0-9_-]{1,64}$/;

export function safeBotDeepLink(value: string | null): string | null {
  if (value === null) return null;
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== NOTHING || url.password !== NOTHING || url.port !== NOTHING) return null;
  if (url.hash !== NOTHING || url.hostname.toLowerCase() !== TELEGRAM_HOST) return null;
  return BOT_PATH.test(url.pathname) && START_QUERY.test(url.search) ? url.href : null;
}
