// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the text for how a test message ended: the delivery outcome the API named, or, for a refusal of the route, the key
 * of its code (not ready: 409; cooldown: 429) or of its status. A cooldown names the seconds to wait when the answer carried a
 * usable Retry-After, else the text without a number. Null for 401, because the session interceptor opens the sign-in page.
 * @param outcome - The delivery outcome of a test message that was sent
 * @param status - HTTP status of a refused test message, 0 when the API was not reachable
 * @param retryAfterSeconds - The seconds of the Retry-After header of a refused test message, null when it had none
 */
import { HttpStatus } from '../constants/http-status.constants';
import { OwnerNotificationErrorKeys, OwnerNotificationTestKeys } from '../constants/owner-notification-error-keys.constants';
import { OwnerNotificationOutcome } from '../constants/owner-notifications.constants';
import { OwnerNotificationOutcomeName } from '../models/owner-notifications/owner-notification-outcome.type';
import { errorKeyFor } from './error-key.helper';

const OUTCOME_KEYS: Readonly<Record<OwnerNotificationOutcomeName, string>> = {
  [OwnerNotificationOutcome.DELIVERED]: OwnerNotificationTestKeys.DELIVERED,
  [OwnerNotificationOutcome.AMBIGUOUS]: OwnerNotificationTestKeys.AMBIGUOUS,
  [OwnerNotificationOutcome.NOT_SENT]: OwnerNotificationTestKeys.NOT_SENT,
  [OwnerNotificationOutcome.TOKEN_REJECTED]: OwnerNotificationTestKeys.TOKEN_REJECTED,
  [OwnerNotificationOutcome.RECIPIENT_UNREACHABLE]: OwnerNotificationTestKeys.RECIPIENT_UNREACHABLE,
  [OwnerNotificationOutcome.REFUSED]: OwnerNotificationTestKeys.REFUSED,
};

export function ownerNotificationOutcomeKey(outcome: OwnerNotificationOutcomeName): string {
  return OUTCOME_KEYS[outcome] ?? OwnerNotificationTestKeys.REFUSED;
}

export function ownerNotificationTestErrorKey(status: number, retryAfterSeconds: number | null): string | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  if (status === HttpStatus.TOO_MANY_REQUESTS) {
    return retryAfterSeconds === null ? OwnerNotificationErrorKeys.COOLDOWN_UNKNOWN : OwnerNotificationErrorKeys.COOLDOWN;
  }
  return errorKeyFor(status, { [HttpStatus.CONFLICT]: OwnerNotificationErrorKeys.NOT_READY });
}
