// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the text for a refused save of the speech settings. A 400 is told apart by the field the API names in the
 * "errors" of its problem details (Engine or $.engine, LocalSttUrl, ApiKey, ReplyVoice); only the field name is read, never a text.
 * 413 gives the "too large" text, status 0 the "Distill does not answer" text, any other status the generic text; null for 401,
 * because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus } from '../constants/http-status.constants';
import { SpeechSaveErrorKeys } from '../constants/speech-error-keys.constants';
import { errorKeyFor } from './error-key.helper';
import { hasProblemDetailsKey } from './problem-details-key.helper';

const FIELD_KEYS: readonly (readonly [string, string])[] = [
  ['Engine', SpeechSaveErrorKeys.ENGINE],
  ['$.engine', SpeechSaveErrorKeys.ENGINE],
  ['LocalSttUrl', SpeechSaveErrorKeys.ADDRESS],
  ['ApiKey', SpeechSaveErrorKeys.KEY_TOO_LONG],
  ['ReplyVoice', SpeechSaveErrorKeys.VOICE],
];

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: SpeechSaveErrorKeys.INVALID,
  [HttpStatus.PAYLOAD_TOO_LARGE]: SpeechSaveErrorKeys.TOO_LARGE,
};

export function speechSaveErrorKey(status: number, body: unknown): string | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  if (status === HttpStatus.BAD_REQUEST) {
    const named = FIELD_KEYS.find(([field]) => hasProblemDetailsKey(body, field));
    if (named) return named[1];
  }
  return errorKeyFor(status, STATUS_KEYS);
}
