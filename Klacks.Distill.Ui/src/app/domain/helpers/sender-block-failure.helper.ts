// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads a refused write of a hidden sender (a rule of the sender blocklist) into the texts the card or the dialog shows. A 400 is
 * told apart by the field the API names in the "errors" of its problem details (only the field name is read, never a text):
 * SubjectPhrase means the same rule already exists (shown at the field), MessageRefId that the note is no mail with a usable,
 * genuine sender address, WholeDomain that the note is of a recognised service, whose domain may not be hidden as a whole; a 400 that names neither gets the generic text. 409 means the list is full, 404 that the note or the
 * rule no longer exists (the caller names which text), 403 that a session signed in with a recovery code may not hide mail,
 * status 0 that Distill does not answer, any other status the generic text. A 401 gives no text and marks the session as ended,
 * because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 * @param notFoundKey - i18n key of the text for a 404 (the note or the rule is gone)
 */
import { HttpStatus } from '../constants/http-status.constants';
import { SenderBlockErrorKeys } from '../constants/sender-block-error-keys.constants';
import { SenderBlockWriteResult } from '../models/sender-block/sender-block-write-result.interface';
import { errorKeyFor } from './error-key.helper';
import { hasProblemDetailsKey } from './problem-details-key.helper';

const SUBJECT_PHRASE_FIELD = 'SubjectPhrase';
const MESSAGE_REF_ID_FIELD = 'MessageRefId';
const WHOLE_DOMAIN_FIELD = 'WholeDomain';

export const SENDER_BLOCK_WRITE_OK: SenderBlockWriteResult = {
  subjectErrorKey: null,
  errorKey: null,
  sessionEnded: false,
};

export function senderBlockFailure(status: number, body: unknown, notFoundKey: string): SenderBlockWriteResult {
  if (status === HttpStatus.UNAUTHORIZED) return { ...SENDER_BLOCK_WRITE_OK, sessionEnded: true };
  if (status === HttpStatus.BAD_REQUEST) {
    if (hasProblemDetailsKey(body, SUBJECT_PHRASE_FIELD)) return { ...SENDER_BLOCK_WRITE_OK, subjectErrorKey: SenderBlockErrorKeys.TWIN };
    if (hasProblemDetailsKey(body, MESSAGE_REF_ID_FIELD)) return { ...SENDER_BLOCK_WRITE_OK, errorKey: SenderBlockErrorKeys.NOT_MAIL };
    if (hasProblemDetailsKey(body, WHOLE_DOMAIN_FIELD)) return { ...SENDER_BLOCK_WRITE_OK, errorKey: SenderBlockErrorKeys.KNOWN_SERVICE_DOMAIN };
  }
  const keys: Readonly<Partial<Record<number, string>>> = {
    [HttpStatus.CONFLICT]: SenderBlockErrorKeys.LIMIT,
    [HttpStatus.NOT_FOUND]: notFoundKey,
    [HttpStatus.FORBIDDEN]: SenderBlockErrorKeys.RESTRICTED,
  };
  return { ...SENDER_BLOCK_WRITE_OK, errorKey: errorKeyFor(status, keys) };
}
