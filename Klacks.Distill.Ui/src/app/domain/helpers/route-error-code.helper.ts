// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the code of a refused route from an HTTP failure: the string member "code" of its JSON body, or null when there is none (a
 * network failure, another body). It reads the shape only, so it does not depend on the HTTP client.
 * @param error - What the HTTP call failed with
 */
const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null;

export function routeErrorCodeOf(error: unknown): string | null {
  if (!isRecord(error) || !isRecord(error['error'])) return null;
  const code = error['error']['code'];
  return typeof code === 'string' ? code : null;
}
