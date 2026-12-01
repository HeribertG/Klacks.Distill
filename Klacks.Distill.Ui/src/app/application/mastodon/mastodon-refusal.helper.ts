// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a refused Mastodon write (adding an account or renewing its key) into what the dialog shows. A 412 names the rights
 * the key lacks and the rights of its application that are not read-only, but only names of the shape of a scope (see
 * knownMastodonScopes); the sentence is chosen by which of the two lists has names, and names none when both are empty or the
 * body has another shape. A 429 keeps the wait when the instance named one in Retry-After (1 to 3600 seconds, the range the API
 * documents), else the sentence says "later". Every other status takes the key of the call's own table, then "not reachable"
 * for status 0, else the generic text (also for 500 and 403). No other text of the answer is used.
 * @param error - The error the HttpClient observable emitted
 * @param keys - The documented statuses of the call and their i18n keys
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MAX_RETRY_AFTER_SECONDS, MIN_RETRY_AFTER_SECONDS } from '../../domain/constants/retry-after.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../shared/http-status.helper';
import { retryAfterSeconds } from '../shared/retry-after.helper';
import { knownMastodonScopes } from './mastodon-scopes.helper';
import { MastodonRefusal } from './mastodon-refusal.interface';
import {
  RATE_LIMITED_KEY,
  RATE_LIMITED_WAIT_KEY,
  SCOPES_BOTH_KEY,
  SCOPES_MISSING_KEY,
  SCOPES_UNNAMED_KEY,
  SCOPES_WRITABLE_KEY,
} from './mastodon-text-keys.constants';

const MISSING_FIELD = 'missingScopes';
const WRITABLE_FIELD = 'writableScopes';

export function mastodonRefusal(error: unknown, keys: Readonly<Partial<Record<number, string>>>): MastodonRefusal {
  const status = statusOf(error);
  if (status === HttpStatus.PRECONDITION_FAILED) {
    const missingScopes = scopesOf(error, MISSING_FIELD);
    const writableScopes = scopesOf(error, WRITABLE_FIELD);
    return { key: scopesKey(missingScopes.length > 0, writableScopes.length > 0), missingScopes, writableScopes, retryAfterSeconds: null };
  }
  if (status === HttpStatus.TOO_MANY_REQUESTS) {
    const seconds = retryAfterSeconds(error);
    const wait = seconds !== null && seconds >= MIN_RETRY_AFTER_SECONDS && seconds <= MAX_RETRY_AFTER_SECONDS ? seconds : null;
    return { key: wait === null ? RATE_LIMITED_KEY : RATE_LIMITED_WAIT_KEY, missingScopes: [], writableScopes: [], retryAfterSeconds: wait };
  }
  return { key: errorKeyFor(status, keys), missingScopes: [], writableScopes: [], retryAfterSeconds: null };
}

function scopesKey(missing: boolean, writable: boolean): string {
  if (missing && writable) return SCOPES_BOTH_KEY;
  if (missing) return SCOPES_MISSING_KEY;
  return writable ? SCOPES_WRITABLE_KEY : SCOPES_UNNAMED_KEY;
}

function scopesOf(error: unknown, field: string): readonly string[] {
  if (!(error instanceof HttpErrorResponse)) return [];
  const body: unknown = error.error;
  if (typeof body !== 'object' || body === null || Array.isArray(body) || !(field in body)) return [];
  return knownMastodonScopes((body as Record<string, unknown>)[field]);
}
