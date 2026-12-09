// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes why a fill ended as it did to the service worker console (chrome://extensions, "Service worker"), for finding out why a
 * page was not filled. Only the outcome, the origin of the page and the browser's error text are written, never a user name, a
 * password or a key.
 * @param outcome - What the fill led to
 * @param origin - The origin of the page, or null when it is unknown or not https
 * @param detail - The browser's error text, if any
 */
const PREFIX = '[Distill vault] fill:';
const UNKNOWN_ORIGIN = '(no https origin)';

export function logFillReason(outcome: string, origin: string | null, detail?: string): void {
  const parts = [PREFIX, outcome, origin ?? UNKNOWN_ORIGIN];
  if (detail !== undefined) parts.push(detail);
  console.info(parts.join(' '));
}
