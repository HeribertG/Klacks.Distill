// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Mirrors the rules of the API for a provider address. endpointChanged: a changed scheme, host or port (the path and the case
 * of the host do not count) makes the server drop the stored key; the page shows its warning from this answer before anything
 * is saved. isAllowedProviderAddress: the one endpoint rule of the API for adding and changing a provider: https; http to this
 * computer also with a key; http to another computer only while the provider needs no key (the server deletes a stored key
 * when the box is off, so it then holds none); never a user name or password, a query or a fragment. isThisComputer: localhost,
 * 127.x.x.x or [::1]. isOtherComputerAddress: an http(s) address that names a host other than this computer.
 * storedAddressLength: the length the server counts, because it appends a trailing slash.
 * @param storedBaseUrl - The address stored today; null when there is none
 * @param typedBaseUrl - What the owner typed (blank = keep the stored address)
 * @param value - The address of a provider as typed
 * @param requiresApiKey - The provider needs a key (after the save)
 * @param hostname - The host name of an address
 */
export const HTTP = 'http:';
export const HTTPS = 'https:';
const HTTP_PROTOCOLS: readonly string[] = [HTTP, HTTPS];
const FRAGMENT_MARK = '#';
const QUERY_MARK = '?';
const AUTHORITY_START = '//';
const PATH_START = '/';
const USER_INFO_MARK = '@';
const TRAILING_SLASH_LENGTH = 1;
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

export function isOtherComputerAddress(value: string): boolean {
  const url = parse(value);
  return url !== null && HTTP_PROTOCOLS.includes(url.protocol) && !isThisComputer(url.hostname);
}

function hasUserInfo(text: string, url: URL): boolean {
  if (url.username !== '' || url.password !== '') return true;
  const start = text.indexOf(AUTHORITY_START);
  const authority = start < 0 ? '' : text.slice(start + AUTHORITY_START.length).split(PATH_START)[0];
  return authority.includes(USER_INFO_MARK);
}

export function storedAddressLength(value: string): number {
  const text = value.trim();
  return text.endsWith(PATH_START) ? text.length : text.length + TRAILING_SLASH_LENGTH;
}

export function isAllowedProviderAddress(value: string, requiresApiKey: boolean): boolean {
  const text = value.trim();
  const url = parse(text);
  if (url === null || text.includes(FRAGMENT_MARK) || text.includes(QUERY_MARK) || hasUserInfo(text, url)) {
    return false;
  }
  return url.protocol === HTTPS || (url.protocol === HTTP && (!requiresApiKey || isThisComputer(url.hostname)));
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
