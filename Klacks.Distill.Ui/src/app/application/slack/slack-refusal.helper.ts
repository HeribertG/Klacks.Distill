// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a refused Slack write (adding an account or renewing its key) into what the dialog shows. A 412 names the missing
 * permissions, but only those known from the Slack app manifest; no other text of the answer is used, and without a known
 * name (or with a body of another shape) the sentence names none. A 429 keeps the wait when Slack named one in Retry-After
 * (1 to 3600 seconds, the range the API documents), else the sentence says "later" (also for a larger, endless or absurdly
 * long number). Every other status takes the key of the call's own table,
 * then "not reachable" for status 0, else the generic text (also for 500 and 403). missingScopesOf reads the names from the
 * answer body without a cast.
 * @param error - The error the HttpClient observable emitted
 * @param keys - The documented statuses of the call and their i18n keys
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { SlackConstants } from '../../domain/constants/slack.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { knownSlackScopes } from '../../domain/helpers/slack-scopes.helper';
import { statusOf } from '../shared/http-status.helper';
import { retryAfterSeconds } from '../shared/retry-after.helper';
import { hasMissingScopesField } from './missing-scopes-body.helper';
import { SlackRefusal } from './slack-refusal.interface';
import { MISSING_SCOPES_KEY, MISSING_SCOPES_UNNAMED_KEY, RATE_LIMITED_KEY, RATE_LIMITED_WAIT_KEY } from './slack-text-keys.constants';

const NO_WAIT_SECONDS = 0;

export function slackRefusal(error: unknown, keys: Readonly<Partial<Record<number, string>>>): SlackRefusal {
  const status = statusOf(error);
  if (status === HttpStatus.PRECONDITION_FAILED) {
    const missingScopes = missingScopesOf(error);
    return { key: missingScopes.length > 0 ? MISSING_SCOPES_KEY : MISSING_SCOPES_UNNAMED_KEY, missingScopes, retryAfterSeconds: null };
  }
  if (status === HttpStatus.TOO_MANY_REQUESTS) {
    const seconds = retryAfterSeconds(error);
    const wait = seconds !== null && seconds > NO_WAIT_SECONDS && seconds <= SlackConstants.RETRY_AFTER_MAX_SECONDS ? seconds : null;
    return { key: wait === null ? RATE_LIMITED_KEY : RATE_LIMITED_WAIT_KEY, missingScopes: [], retryAfterSeconds: wait };
  }
  return { key: errorKeyFor(status, keys), missingScopes: [], retryAfterSeconds: null };
}

export function missingScopesOf(error: unknown): readonly string[] {
  if (!(error instanceof HttpErrorResponse)) return [];
  const body: unknown = error.error;
  return hasMissingScopesField(body) ? knownSlackScopes(body.missingScopes) : [];
}
