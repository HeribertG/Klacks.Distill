// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the code of a refusal of the notification routes from the error body ({ "code": "NoBot" }). Only that one field is read, and
 * only when it is a text; anything else gives null.
 * @param body - The error body the HttpClient gave, of unknown shape
 */
const CODE_FIELD = 'code';

export function ownerNotificationErrorCodeOf(body: unknown): string | null {
  if (typeof body !== 'object' || body === null) return null;
  const code: unknown = (body as Record<string, unknown>)[CODE_FIELD];
  return typeof code === 'string' ? code : null;
}
