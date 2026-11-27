// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether the body of a refused Slack write (412) is an object with a top-level missingScopes field: the plain
 * answer { missingScopes } of the API, or the same field as an extension of problem details (ASP.NET writes extensions at
 * the top level). The field's value is not checked here; knownSlackScopes keeps only known scope names from it.
 * @param body - The error body the HttpClient gave, of unknown shape
 */
const MISSING_SCOPES_FIELD = 'missingScopes';

export function hasMissingScopesField(body: unknown): body is { readonly missingScopes: unknown } {
  return typeof body === 'object' && body !== null && !Array.isArray(body) && MISSING_SCOPES_FIELD in body;
}
