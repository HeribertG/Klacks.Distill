// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the Retry-After header of an answer as a number of seconds. Only a plain whole number inside the range the API promises
 * (1 to 3600) counts; a missing header, an empty or fractional value, a date, zero, a negative number, a number above the range
 * and anything else gives null, which the caller treats like "no header".
 * @param raw - The header value as the HTTP client gives it, null when the header is absent
 */
import { MAX_RETRY_AFTER_SECONDS, MIN_RETRY_AFTER_SECONDS } from '../constants/retry-after.constants';

const WHOLE_NUMBER = /^[0-9]+$/;

export function retryAfterSecondsOf(raw: string | null): number | null {
  if (raw === null) return null;
  const text = raw.trim();
  if (!WHOLE_NUMBER.test(text)) return null;
  const seconds = Number(text);
  return seconds >= MIN_RETRY_AFTER_SECONDS && seconds <= MAX_RETRY_AFTER_SECONDS ? seconds : null;
}
