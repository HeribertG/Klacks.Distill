// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Mirrors the rule of the API for a provider address: a changed scheme, host or port (the path and the case of the host do
 * not count) makes the server drop the stored key. The page shows its warning from this answer before anything is saved.
 * @param storedBaseUrl - The address stored today; null when there is none
 * @param typedBaseUrl - What the owner typed (blank = keep the stored address)
 */
const HTTP_PROTOCOLS: readonly string[] = ['http:', 'https:'];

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
