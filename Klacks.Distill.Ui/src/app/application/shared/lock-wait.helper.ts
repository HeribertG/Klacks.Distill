// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The wait of a locked attempt in whole minutes, at least one: from the Retry-After header of a 429, null for every other answer
 * and for a 429 without a readable header.
 * @param error - The error an HttpClient observable emitted
 */
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { SECONDS_PER_MINUTE } from '../../domain/constants/time.constants';
import { statusOf } from './http-status.helper';
import { retryAfterSeconds } from './retry-after.helper';

const MIN_WAIT_MINUTES = 1;

export function lockedWaitMinutes(error: unknown): number | null {
  const seconds = statusOf(error) === HttpStatus.TOO_MANY_REQUESTS ? retryAfterSeconds(error) : null;
  return seconds === null ? null : Math.max(MIN_WAIT_MINUTES, Math.ceil(seconds / SECONDS_PER_MINUTE));
}