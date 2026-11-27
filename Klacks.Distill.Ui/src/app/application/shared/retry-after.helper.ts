// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the Retry-After header of a refused request as whole seconds; null when it is missing or not a number of
 * seconds (Distill sends seconds, never a date).
 * @param error - The error an HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { RETRY_AFTER_HEADER_NAME } from '../../domain/constants/request-header.constants';

const WHOLE_SECONDS = /^\d+$/;

export function retryAfterSeconds(error: unknown): number | null {
  if (!(error instanceof HttpErrorResponse)) return null;
  const value = error.headers.get(RETRY_AFTER_HEADER_NAME)?.trim() ?? '';
  return WHOLE_SECONDS.test(value) ? Number(value) : null;
}
