// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Recognises the one form of an id the server issues: a GUID of 32 hexadecimal digits in five groups separated by dashes. Ids from the
 * server, from the Distill page and from extension pages are checked with it before they reach a request path or the AAD.
 * @param value - Anything that claims to be an id
 */
const GUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function isGuid(value: unknown): value is string {
  return typeof value === 'string' && GUID_PATTERN.test(value);
}
