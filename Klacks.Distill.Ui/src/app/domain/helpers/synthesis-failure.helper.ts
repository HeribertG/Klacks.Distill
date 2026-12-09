// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Names why a spoken reply could not be produced, from the status of the refused request and its error body (an ArrayBuffer,
 * because the synthesize call asks for bytes; only { "kind": ... } is read from it, never a text): 409 is "not set up", "voice
 * not installed" or "the speech models are still being installed" / "will be tried again" by the kind, 429 busy, 502 by the kind, 400, 413 and 415 not accepted, status 0 "Distill does not answer";
 * null for 401, because the session interceptor opens the sign-in page. synthesisErrorKey gives the i18n key of a failure.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 * @param failure - A failure as synthesisFailureOf named it
 */
import { HttpStatus } from '../constants/http-status.constants';
import { SpeechModelKeys, SpeechVoiceErrorKeys } from '../constants/speech-error-keys.constants';
import { SpeechFailureKind, SynthesisFailure } from '../constants/speech.constants';
import { SynthesisFailureName } from '../models/speech/synthesis-failure.type';
import { GENERIC_ERROR_KEY, UNREACHABLE_ERROR_KEY } from './error-key.helper';
import { speechFailureKindOf } from './speech-failure-kind.helper';

const ARRAY_BUFFER_TAG = '[object ArrayBuffer]';
const MAX_ERROR_BODY_BYTES = 1024;

const CONFLICT_FAILURES: Readonly<Record<string, SynthesisFailureName>> = {
  [SynthesisFailure.VOICE_NOT_INSTALLED]: SynthesisFailure.VOICE_NOT_INSTALLED,
  [SynthesisFailure.MODELS_INSTALLING]: SynthesisFailure.MODELS_INSTALLING,
  [SynthesisFailure.MODELS_INSTALL_RETRYING]: SynthesisFailure.MODELS_INSTALL_RETRYING,
};

const BAD_GATEWAY_FAILURES: Readonly<Record<string, SynthesisFailureName>> = {
  [SpeechFailureKind.UNREACHABLE]: SynthesisFailure.UNREACHABLE,
  [SpeechFailureKind.REFUSED]: SynthesisFailure.REFUSED,
  [SpeechFailureKind.BAD_ANSWER]: SynthesisFailure.BAD_ANSWER,
};

const KEYS: Readonly<Record<SynthesisFailureName, string>> = {
  [SynthesisFailure.NOT_CONFIGURED]: SpeechVoiceErrorKeys.NOT_CONFIGURED,
  [SynthesisFailure.VOICE_NOT_INSTALLED]: SpeechVoiceErrorKeys.VOICE_NOT_INSTALLED,
  [SynthesisFailure.MODELS_INSTALLING]: SpeechModelKeys.INSTALLING,
  [SynthesisFailure.MODELS_INSTALL_RETRYING]: SpeechModelKeys.RETRYING,
  [SynthesisFailure.BUSY]: SpeechVoiceErrorKeys.BUSY,
  [SynthesisFailure.UNREACHABLE]: SpeechVoiceErrorKeys.UNREACHABLE,
  [SynthesisFailure.REFUSED]: SpeechVoiceErrorKeys.REFUSED,
  [SynthesisFailure.BAD_ANSWER]: SpeechVoiceErrorKeys.BAD_ANSWER,
  [SynthesisFailure.REJECTED]: SpeechVoiceErrorKeys.REJECTED,
  [SynthesisFailure.NETWORK]: UNREACHABLE_ERROR_KEY,
  [SynthesisFailure.OTHER]: GENERIC_ERROR_KEY,
};

const parsedBody = (body: unknown): unknown => {
  if (Object.prototype.toString.call(body) !== ARRAY_BUFFER_TAG) return body;
  const bytes = body as ArrayBuffer;
  if (bytes.byteLength === 0 || bytes.byteLength > MAX_ERROR_BODY_BYTES) return null;
  try {
    return JSON.parse(new TextDecoder().decode(bytes)) as unknown;
  } catch {
    return null;
  }
};

export function synthesisFailureOf(status: number, body: unknown): SynthesisFailureName | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  const kind = speechFailureKindOf(parsedBody(body));
  switch (status) {
    case HttpStatus.UNREACHABLE:
      return SynthesisFailure.NETWORK;
    case HttpStatus.CONFLICT:
      return kind !== null && Object.hasOwn(CONFLICT_FAILURES, kind) ? CONFLICT_FAILURES[kind] : SynthesisFailure.NOT_CONFIGURED;
    case HttpStatus.TOO_MANY_REQUESTS:
      return SynthesisFailure.BUSY;
    case HttpStatus.BAD_GATEWAY:
      return (kind === null ? undefined : BAD_GATEWAY_FAILURES[kind]) ?? SynthesisFailure.OTHER;
    case HttpStatus.BAD_REQUEST:
    case HttpStatus.PAYLOAD_TOO_LARGE:
    case HttpStatus.UNSUPPORTED_MEDIA_TYPE:
      return SynthesisFailure.REJECTED;
    default:
      return SynthesisFailure.OTHER;
  }
}

export function synthesisErrorKey(failure: SynthesisFailureName): string {
  return KEYS[failure];
}
