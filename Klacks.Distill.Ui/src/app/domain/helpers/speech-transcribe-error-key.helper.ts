// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the text for a failed transcription: 409 not set up, or by its kind the calm hint that the speech models are
 * still being installed or will be tried again, 429 busy, 502 by its kind (no answer or too slow,
 * refused, unreadable answer), 413 too large, 415 and 400 not accepted, status 0 the "Distill does not answer" text, any other
 * status the generic text; null for 401, because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus } from '../constants/http-status.constants';
import { SpeechErrorKeys } from '../constants/speech-error-keys.constants';
import { SpeechFailureKind } from '../constants/speech.constants';
import { errorKeyFor } from './error-key.helper';
import { speechModelInstallKey } from './speech-model-install-key.helper';
import { speechFailureKindOf } from './speech-failure-kind.helper';

const BAD_GATEWAY_KEYS: Readonly<Record<string, string>> = {
  [SpeechFailureKind.UNREACHABLE]: SpeechErrorKeys.UNREACHABLE,
  [SpeechFailureKind.REFUSED]: SpeechErrorKeys.REFUSED,
  [SpeechFailureKind.BAD_ANSWER]: SpeechErrorKeys.BAD_ANSWER,
};

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.CONFLICT]: SpeechErrorKeys.NOT_CONFIGURED,
  [HttpStatus.TOO_MANY_REQUESTS]: SpeechErrorKeys.BUSY,
  [HttpStatus.PAYLOAD_TOO_LARGE]: SpeechErrorKeys.TOO_LARGE,
  [HttpStatus.UNSUPPORTED_MEDIA_TYPE]: SpeechErrorKeys.REJECTED,
  [HttpStatus.BAD_REQUEST]: SpeechErrorKeys.REJECTED,
};

export function speechTranscribeErrorKey(status: number, body: unknown): string | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  if (status === HttpStatus.CONFLICT) return speechModelInstallKey(speechFailureKindOf(body)) ?? SpeechErrorKeys.NOT_CONFIGURED;
  if (status === HttpStatus.BAD_GATEWAY) {
    const kind = speechFailureKindOf(body);
    return (kind === null ? undefined : BAD_GATEWAY_KEYS[kind]) ?? errorKeyFor(status, {});
  }
  return errorKeyFor(status, STATUS_KEYS);
}
