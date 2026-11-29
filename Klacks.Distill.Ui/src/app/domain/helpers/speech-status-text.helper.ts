// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the one-line text for the state of the speech recognition: ready, or the reason it is not (not set up,
 * the service does not answer, the service refused). Null while the state is not known.
 * @param status - The answer of the status route; null before the first answer
 */
import { SpeechReason } from '../constants/speech.constants';
import { SpeechStatusKeys } from '../constants/speech-error-keys.constants';
import { SpeechStatus } from '../models/speech/speech-status.interface';

const REASON_KEYS: Readonly<Record<string, string>> = {
  [SpeechReason.UNREACHABLE]: SpeechStatusKeys.UNREACHABLE,
  [SpeechReason.REFUSED]: SpeechStatusKeys.REFUSED,
};

export function speechStatusTextKey(status: SpeechStatus | null): string | null {
  if (status === null) return null;
  if (status.ready) return SpeechStatusKeys.READY;
  return (status.reason === null ? undefined : REASON_KEYS[status.reason]) ?? SpeechStatusKeys.NOT_CONFIGURED;
}
