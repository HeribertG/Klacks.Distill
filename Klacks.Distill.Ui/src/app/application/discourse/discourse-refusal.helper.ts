// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a refused start of a Discourse authorisation (new forum or renewal) into what the dialog shows. A 424 names its reason
 * (the address is no Discourse forum, the forum has no code login, the forum does not allow the read permission), taken only from
 * the three known words. A 429 keeps the wait when the API named one in Retry-After (1 to 3600 seconds, the range the API
 * documents), else the sentence says "later". Every other status takes the key of the call's own table, then "not reachable" for
 * status 0, else the generic text. No other text of the answer is used.
 * @param error - The error the HttpClient observable emitted
 * @param keys - The documented statuses of the call and their i18n keys
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MAX_RETRY_AFTER_SECONDS, MIN_RETRY_AFTER_SECONDS } from '../../domain/constants/retry-after.constants';
import { errorKeyFor, GENERIC_ERROR_KEY } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../shared/http-status.helper';
import { retryAfterSeconds } from '../shared/retry-after.helper';
import { DiscourseRefusal } from './discourse-refusal.interface';
import { DISCOURSE_RATE_LIMITED_KEY, DISCOURSE_RATE_LIMITED_WAIT_KEY, DISCOURSE_REASON_KEYS } from './discourse-text-keys.constants';

const REASON_FIELD = 'reason';

export function discourseRefusal(error: unknown, keys: Readonly<Partial<Record<number, string>>>): DiscourseRefusal {
  const status = statusOf(error);
  if (status === HttpStatus.FAILED_DEPENDENCY) return { key: reasonKey(error), retryAfterSeconds: null };
  if (status === HttpStatus.TOO_MANY_REQUESTS) {
    const seconds = retryAfterSeconds(error);
    const wait = seconds !== null && seconds >= MIN_RETRY_AFTER_SECONDS && seconds <= MAX_RETRY_AFTER_SECONDS ? seconds : null;
    return { key: wait === null ? DISCOURSE_RATE_LIMITED_KEY : DISCOURSE_RATE_LIMITED_WAIT_KEY, retryAfterSeconds: wait };
  }
  return { key: errorKeyFor(status, keys), retryAfterSeconds: null };
}

function reasonKey(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) return GENERIC_ERROR_KEY;
  const body: unknown = error.error;
  if (typeof body !== 'object' || body === null || Array.isArray(body) || !(REASON_FIELD in body)) return GENERIC_ERROR_KEY;
  const reason = (body as Record<string, unknown>)[REASON_FIELD];
  return typeof reason === 'string' && Object.hasOwn(DISCOURSE_REASON_KEYS, reason) ? DISCOURSE_REASON_KEYS[reason] : GENERIC_ERROR_KEY;
}
