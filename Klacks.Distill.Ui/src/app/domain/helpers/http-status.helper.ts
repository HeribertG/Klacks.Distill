// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the HTTP status of a failed request; 0 when the API was not reachable or the error is not an HTTP error.
 * @param error - The error an HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from '../constants/http-status.constants';

export function statusOf(error: unknown): number {
  return error instanceof HttpErrorResponse ? error.status : HttpStatus.UNREACHABLE;
}
