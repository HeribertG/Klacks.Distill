// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the kind of a refused speech request from its error body ({ "kind": "Busy" } and so on). Only the kind is read,
 * never a text; null when the body has none.
 * @param body - The error body the HttpClient gave, of unknown shape
 */
const KIND_FIELD = 'kind';

export function speechFailureKindOf(body: unknown): string | null {
  if (typeof body !== 'object' || body === null || !(KIND_FIELD in body)) return null;
  const kind: unknown = (body as Record<string, unknown>)[KIND_FIELD];
  return typeof kind === 'string' ? kind : null;
}
