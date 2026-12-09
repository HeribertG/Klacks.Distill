// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The origin rules of the vault. A service login is HTTPS only, without credentials in the address, and is matched by exact origin
 * (scheme, host and port), never by suffix or registrable domain. The Distill address is HTTPS, or plain HTTP only on this computer
 * (127.0.0.1, which a local Distill uses and forwards localhost to; localhost only for a Distill that listens under that name).
 * Host permissions are requested per exact host; a host with a wildcard
 * character is no address here, because a match pattern would read it as "every host".
 * @param url - An address typed by the owner or seen in a tab
 * @param expected - The exact origin stored with an entry
 * @param origin - An origin returned by these rules
 */
const HTTPS = 'https:';
const HTTP = 'http:';
const LOCAL_HOSTS: readonly string[] = ['localhost', '127.0.0.1'];
const HOST_PATTERN_SUFFIX = '/*';
const WILDCARD = '*';
const INVALID_ORIGIN = 'invalid origin';

function parse(url: string): URL | null {
  try {
    const parsed = new URL(url);
    return parsed.hostname.includes(WILDCARD) ? null : parsed;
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

export function isExactOrigin(url: string, expected: string): boolean {
  return toServiceOrigin(url) === expected;
}

export function toDistillOrigin(url: string): string | null {
  const parsed = parse(url);
  if (parsed === null || hasCredentials(parsed)) return null;
  if (parsed.protocol === HTTPS) return parsed.origin;
  return parsed.protocol === HTTP && LOCAL_HOSTS.includes(parsed.hostname) ? parsed.origin : null;
}

export function hostPattern(origin: string): string {
  const parsed = parse(origin);
  if (parsed === null || parsed.hostname === '') throw new Error(INVALID_ORIGIN);
  return `${parsed.protocol}//${parsed.hostname}${HOST_PATTERN_SUFFIX}`;
}
