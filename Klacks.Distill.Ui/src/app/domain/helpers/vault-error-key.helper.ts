// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the text for a refused call of the owner's channel vault routes. These routes send no refusal words, so the status
 * alone decides: a 400 says the request was not valid, a 404 says the browser is no longer paired, status 0 gives the "does not
 * answer" text and anything else the generic text; null for a 401, because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 */
import { HttpStatus } from '../constants/http-status.constants';
import { VaultErrorKeys } from '../constants/vault-error-keys.constants';
import { errorKeyFor } from './error-key.helper';

const KEYS_BY_STATUS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: VaultErrorKeys.INVALID,
  [HttpStatus.NOT_FOUND]: VaultErrorKeys.NOT_FOUND,
};

export function vaultErrorKey(status: number): string | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  return errorKeyFor(status, KEYS_BY_STATUS);
}
