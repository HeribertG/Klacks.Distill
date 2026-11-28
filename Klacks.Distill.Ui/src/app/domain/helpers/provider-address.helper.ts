// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Mirrors the rules of the API for a provider address. endpointChanged: a changed scheme, host or port (the path and the case
 * of the host do not count) makes the server drop the stored key; the page shows its warning from this answer before anything
 * is saved. isAllowedNewProviderAddress: the address of a new provider is https, or http only to this computer, with no user
 * name or password and no fragment. isThisComputer: localhost, 127.x.x.x or [::1].
 * @param storedBaseUrl - The address stored today; null when there is none
 * @param typedBaseUrl - What the owner typed (blank = keep the stored address)
 * @param value - The address of a new provider as typed
 * @param hostname - The host name of an address
 */
export const HTTP = 'http:';
export const HTTPS = 'https:';
const HTTP_PROTOCOLS: readonly string[] = [HTTP, HTTPS];
const FRAGMENT_MARK = '#';
const LOCAL_HOST_NAME = 'localhost';
const IPV6_LOOPBACK = '[::1]';
const IPV4_LOOPBACK = /^127(?:\.\d{1,3}){3}$/;

function parse(value: string): URL | null {
  try {
    return new URL(value.trim());
  } catch {
    return null;
  }
}

export function isAbsoluteHttpUrl(value: string): boolean {
  const url = parse(value);
  return url !== null && HTTP_PROTOCOLS.includes(url.protocol);
}

export function isThisComputer(hostname: string): boolean {
  const host = hostname.toLowerCase();
  return host === LOCAL_HOST_NAME || host === IPV6_LOOPBACK || IPV4_LOOPBACK.test(host);
}

export function isAllowedNewProviderAddress(value: string): boolean {
  const text = value.trim();
  const url = parse(text);
  if (url === null || text.includes(FRAGMENT_MARK) || url.username !== '' || url.password !== '') {
    return false;
  }
  return url.protocol === HTTPS || (url.protocol === HTTP && isThisComputer(url.hostname));
}

export function endpointChanged(storedBaseUrl: string | null, typedBaseUrl: string): boolean {
  if (typedBaseUrl.trim() === '') {
    return false;
  }
  const typed = parse(typedBaseUrl);
  if (typed === null) {
    return false;
  }
  const stored = storedBaseUrl === null ? null : parse(storedBaseUrl);
  if (stored === null) {
    return true;
  }
  return stored.protocol !== typed.protocol || stored.hostname !== typed.hostname || stored.port !== typed.port;
}
