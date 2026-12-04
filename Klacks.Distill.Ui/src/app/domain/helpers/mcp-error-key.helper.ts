// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the text for a refused call of the routes for external AI tools. The API names its refusal in the field "result"
 * of the body (409 TooManyTokens, DisabledByConfiguration or NotAvailableInInternetMode, 400 LabelInvalid); a name counts only for the status it belongs to. Any
 * other 400 gives the general "invalid" text, a 404 says the key is gone, status 0 the "does not answer" text and anything else the
 * generic text; null for a 401, because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { McpRefusalResult } from '../constants/mcp.constants';
import { McpErrorKeys } from '../constants/mcp-error-keys.constants';
import { HttpStatus } from '../constants/http-status.constants';
import { errorKeyFor } from './error-key.helper';

const RESULT_FIELD = 'result';

const KEYS_BY_STATUS_AND_RESULT: Readonly<Partial<Record<number, Readonly<Record<string, string>>>>> = {
  [HttpStatus.CONFLICT]: {
    [McpRefusalResult.TOO_MANY_KEYS]: McpErrorKeys.TOO_MANY_KEYS,
    [McpRefusalResult.DISABLED_BY_CONFIGURATION]: McpErrorKeys.DISABLED_BY_CONFIGURATION,
    [McpRefusalResult.NOT_AVAILABLE_IN_INTERNET_MODE]: McpErrorKeys.INTERNET_MODE,
  },
  [HttpStatus.BAD_REQUEST]: { [McpRefusalResult.LABEL_INVALID]: McpErrorKeys.LABEL_INVALID },
};

const KEYS_BY_STATUS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: McpErrorKeys.INVALID,
  [HttpStatus.NOT_FOUND]: McpErrorKeys.NOT_FOUND,
};

export function mcpRefusalResultOf(body: unknown): string | null {
  if (typeof body !== 'object' || body === null || Array.isArray(body)) return null;
  const result = (body as Record<string, unknown>)[RESULT_FIELD];
  return typeof result === 'string' && result !== '' ? result : null;
}

export function mcpErrorKey(status: number, body: unknown): string | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  const result = mcpRefusalResultOf(body);
  const names = KEYS_BY_STATUS_AND_RESULT[status];
  const named = result !== null && names !== undefined && Object.hasOwn(names, result) ? names[result] : undefined;
  return named ?? errorKeyFor(status, KEYS_BY_STATUS);
}
