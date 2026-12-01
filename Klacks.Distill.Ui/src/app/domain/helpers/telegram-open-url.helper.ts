// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Returns the address of a Telegram message only when it is exactly the supergroup message link the API builds,
 * "https://t.me/c/<channel id>/<message id>" with positive decimal ids: https, the host t.me as the URL parser normalises it, no
 * user name, password, port, query or fragment. Anything else gives null, and the page then shows no open link. The API builds
 * and checks the address already; this is the second check in the browser. safeTelegramAppUrl returns the address of a private
 * chat only when it is exactly "tg://user?id=<user id>" with a positive decimal id (it starts the Telegram program, nothing more),
 * compared as text because a tg: address has no host the URL parser could normalise.
 * @param value - The openUrl of a note, null when the note has none
 */
const HTTPS_PROTOCOL = 'https:';
const TELEGRAM_HOST = 't.me';
const SUPERGROUP_MESSAGE_PATH = /^\/c\/[1-9][0-9]{0,18}\/[1-9][0-9]{0,9}$/;
const NOTHING = '';
const USER_APP_URL = /^tg:\/\/user\?id=[1-9][0-9]{0,18}$/;

export function safeTelegramOpenUrl(value: string | null): string | null {
  if (value === null) return null;
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== HTTPS_PROTOCOL || url.username !== NOTHING || url.password !== NOTHING || url.port !== NOTHING) return null;
  if (url.search !== NOTHING || url.hash !== NOTHING || url.hostname.toLowerCase() !== TELEGRAM_HOST) return null;
  return SUPERGROUP_MESSAGE_PATH.test(url.pathname) ? url.href : null;
}

export function safeTelegramAppUrl(value: string | null): string | null {
  return value !== null && USER_APP_URL.test(value) ? value : null;
}
