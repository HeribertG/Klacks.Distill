// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the text for a refused save of the notification settings. A 400 is told apart by the field the API names in the
 * "errors" of its problem details (Language, LinkBaseUrl, BotToken; only the field name is read, never a text); 424 says the bot
 * service could not be asked; 413 is too large; status 0 gives the "does not answer" text, any other status the generic text; null
 * for 401, because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus } from '../constants/http-status.constants';
import { OwnerNotificationErrorKeys } from '../constants/owner-notification-error-keys.constants';
import { errorKeyFor } from './error-key.helper';
import { hasProblemDetailsKey } from './problem-details-key.helper';

const FIELD_KEYS: readonly (readonly [string, string])[] = [
  ['Language', OwnerNotificationErrorKeys.LANGUAGE],
  ['$.language', OwnerNotificationErrorKeys.LANGUAGE],
  ['LinkBaseUrl', OwnerNotificationErrorKeys.LINK],
  ['$.linkBaseUrl', OwnerNotificationErrorKeys.LINK],
  ['BotToken', OwnerNotificationErrorKeys.TOKEN],
  ['$.botToken', OwnerNotificationErrorKeys.TOKEN],
];

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: OwnerNotificationErrorKeys.INVALID,
  [HttpStatus.PAYLOAD_TOO_LARGE]: OwnerNotificationErrorKeys.TOO_LARGE,
  [HttpStatus.FAILED_DEPENDENCY]: OwnerNotificationErrorKeys.BOT_UNREACHABLE,
};

export function ownerNotificationSaveErrorKey(status: number, body: unknown): string | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  if (status === HttpStatus.BAD_REQUEST) {
    const named = FIELD_KEYS.find(([field]) => hasProblemDetailsKey(body, field));
    if (named) return named[1];
  }
  return errorKeyFor(status, STATUS_KEYS);
}
