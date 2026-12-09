// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes why a fill ended as it did to the service worker console (chrome://extensions, "Service worker"), for finding out why a
 * page was not filled. Only the outcome, the origin of the page and the browser's error text are written, never a user name, a
 * password or a key. Every address in the text is cut down to its origin, because the browser names the full page address in its
 * error text, and a path, query or fragment can carry a reset token or a sign-in code.
 * @param outcome - What the fill led to
 * @param origin - The origin of the page, or null when it is unknown or not https
 * @param detail - The browser's error text, if any
 */
const PREFIX = '[Distill vault] fill:';
const UNKNOWN_ORIGIN = '(no https origin)';
const ADDRESS_IN_TEXT = /([a-z][a-z0-9+.-]*:\/\/[^/\s"'<>?#]+)[^\s"'<>]*/gi;
const ORIGIN_OF_ADDRESS = '$1';

export function logFillReason(outcome: string, origin: string | null, detail?: string): void {
  const parts = [PREFIX, outcome, origin ?? UNKNOWN_ORIGIN];
  if (detail !== undefined) parts.push(detail.replace(ADDRESS_IN_TEXT, ORIGIN_OF_ADDRESS));
  console.info(parts.join(' '));
}
