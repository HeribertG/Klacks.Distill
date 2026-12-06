// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two readings of a failed request: statusOf gives its HTTP status (0 when the API was not reachable or the error is not
 * an HTTP error; HANDLED_ON_RECOVERY_WAY when the recovery-way interceptor already told the owner), isTransientStatus tells whether that status is only a passing disturbance.
 * @param error - The error an HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { RecoveryWayHandledError } from '../../domain/errors/recovery-way-handled.error';

/**
 * True for a failure that says nothing about the request itself (API not reachable, timeout, overload, server error); 502
 * is excluded because the Microsoft sign-in routes use it for a final failure at Microsoft.
 * @param status - HTTP status, 0 when the API was not reachable
 */
export function isTransientStatus(status: number): boolean {
  return (
    status === HttpStatus.UNREACHABLE ||
    status === HttpStatus.REQUEST_TIMEOUT ||
    status === HttpStatus.TOO_MANY_REQUESTS ||
    (status >= HttpStatus.INTERNAL_SERVER_ERROR && status !== HttpStatus.BAD_GATEWAY)
  );
}

export function statusOf(error: unknown): number {
  if (error instanceof RecoveryWayHandledError) return HttpStatus.HANDLED_ON_RECOVERY_WAY;
  return error instanceof HttpErrorResponse ? error.status : HttpStatus.UNREACHABLE;
}
