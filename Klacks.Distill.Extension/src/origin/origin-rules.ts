// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The origin rules of the vault. A service login is HTTPS only, without credentials in the address, and is matched by exact origin
 * (scheme, host and port), never by suffix or registrable domain.
 * @param url - An address typed by the owner or seen in a tab
 */
const HTTPS = 'https:';

function parse(url: string): URL | null {
  try {
    return new URL(url);
  } catch {
    return null;
  }
}

function hasCredentials(url: URL): boolean {
  return url.username !== '' || url.password !== '';
}

export function toServiceOrigin(url: string): string | null {
  const parsed = parse(url);
  return parsed !== null && parsed.protocol === HTTPS && !hasCredentials(parsed) ? parsed.origin : null;
}
