// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns what a refused or broken assistant request tells into an error code. The API answers before the stream with a status
 * and the body { "code": ... }; a code the client does not know, or a status it does not expect, is Internal. 401 is the ended
 * session. The text of a body is never used.
 * @param status - The HTTP status of the answer
 * @param body - The parsed body of the answer, of unknown shape (null when there is none)
 */
import { HttpStatus } from '../constants/http-status.constants';
import { ASSISTANT_SERVER_ERROR_CODES } from '../constants/assistant-error-codes.constants';
import { AssistantErrorCode, AssistantServerErrorCode } from '../models/assistant/assistant-error-code.type';

const CODE_FIELD = 'code';

export function isServerErrorCode(value: unknown): value is AssistantServerErrorCode {
  return typeof value === 'string' && (ASSISTANT_SERVER_ERROR_CODES as readonly string[]).includes(value);
}

export function assistantErrorCodeOf(status: number, body: unknown): AssistantErrorCode {
  if (status === HttpStatus.UNAUTHORIZED) return 'SessionEnded';
  const code = typeof body === 'object' && body !== null ? (body as Record<string, unknown>)[CODE_FIELD] : undefined;
  if (isServerErrorCode(code)) return code;
  if (status === HttpStatus.PAYLOAD_TOO_LARGE || status === HttpStatus.UNSUPPORTED_MEDIA_TYPE || status === HttpStatus.BAD_REQUEST) {
    return 'InvalidRequest';
  }
  return 'Internal';
}
