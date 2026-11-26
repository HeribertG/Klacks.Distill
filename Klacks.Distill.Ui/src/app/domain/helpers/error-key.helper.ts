// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns the status of a failed request into an i18n key: the key the call documents for that status, else the
 * "not reachable" text for status 0, else the generic text (also for 403, 413 and any status nobody expects).
 * @param status - HTTP status, 0 when the API was not reachable
 * @param keys - Documented status codes of the call and their i18n keys
 */
import { HttpStatus } from '../constants/http-status.constants';

export const GENERIC_ERROR_KEY = 'errors.generic';
export const UNREACHABLE_ERROR_KEY = 'errors.unreachable';

export function errorKeyFor(status: number, keys: Readonly<Partial<Record<number, string>>>): string {
  return keys[status] ?? (status === HttpStatus.UNREACHABLE ? UNREACHABLE_ERROR_KEY : GENERIC_ERROR_KEY);
}
