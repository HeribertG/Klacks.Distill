// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether the body of a refused request (400 problem details of ASP.NET) names a field in its "errors" object, for
 * example "ListedAtUtc". Only the key is read, never the text of the message.
 * @param body - The error body the HttpClient gave, of unknown shape
 * @param key - The field name as the API writes it
 */
const ERRORS_FIELD = 'errors';

export function hasProblemDetailsKey(body: unknown, key: string): boolean {
  if (typeof body !== 'object' || body === null || !(ERRORS_FIELD in body)) return false;
  const errors: unknown = (body as Record<string, unknown>)[ERRORS_FIELD];
  return typeof errors === 'object' && errors !== null && !Array.isArray(errors) && Object.hasOwn(errors, key);
}
