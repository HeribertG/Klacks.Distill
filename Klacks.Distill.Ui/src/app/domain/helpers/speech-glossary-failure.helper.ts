// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads a refused write of the name list into the texts the card shows. A 400 is told apart by the fields the API names in
 * the "errors" of its problem details (Term, Mishearings; both can be named at once, and only the field name is read, never a
 * text); a 400 that names neither gets the generic text. 409 means the list is full, 404 that the entry no longer exists, status
 * 0 that Distill does not answer, any other status the generic text. A 401 gives no text and marks the session as ended, because
 * the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus } from '../constants/http-status.constants';
import { SpeechGlossaryErrorKeys } from '../constants/speech-glossary-error-keys.constants';
import { SpeechGlossaryWriteResult } from '../models/speech/speech-glossary-write-result.interface';
import { errorKeyFor } from './error-key.helper';
import { hasProblemDetailsKey } from './problem-details-key.helper';

const TERM_FIELD = 'Term';
const MISHEARINGS_FIELD = 'Mishearings';

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.CONFLICT]: SpeechGlossaryErrorKeys.LIMIT,
  [HttpStatus.NOT_FOUND]: SpeechGlossaryErrorKeys.NOT_FOUND,
};

export const SPEECH_GLOSSARY_WRITE_OK: SpeechGlossaryWriteResult = {
  termErrorKey: null,
  mishearingsErrorKey: null,
  errorKey: null,
  sessionEnded: false,
};

export function speechGlossaryFailure(status: number, body: unknown): SpeechGlossaryWriteResult {
  if (status === HttpStatus.UNAUTHORIZED) return { ...SPEECH_GLOSSARY_WRITE_OK, sessionEnded: true };
  if (status === HttpStatus.BAD_REQUEST) {
    const termErrorKey = hasProblemDetailsKey(body, TERM_FIELD) ? SpeechGlossaryErrorKeys.TERM : null;
    const mishearingsErrorKey = hasProblemDetailsKey(body, MISHEARINGS_FIELD) ? SpeechGlossaryErrorKeys.MISHEARINGS : null;
    if (termErrorKey !== null || mishearingsErrorKey !== null) {
      return { ...SPEECH_GLOSSARY_WRITE_OK, termErrorKey, mishearingsErrorKey };
    }
  }
  return { ...SPEECH_GLOSSARY_WRITE_OK, errorKey: errorKeyFor(status, STATUS_KEYS) };
}
