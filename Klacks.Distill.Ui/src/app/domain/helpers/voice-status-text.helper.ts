// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the one-line text for the state of the voice: ready, or the reason it is not (not set up, the voice model is
 * not installed, the speech models are still being installed or will be tried again, the service does not answer, the service refused or answered unreadably). The text for "not known" is for a
 * state that could not be read.
 * @param status - The answer of the voice route; null when it is not known
 */
import { SpeechModelKeys, SpeechVoiceErrorKeys } from '../constants/speech-error-keys.constants';
import { SpeechFailureKind, SynthesisFailure } from '../constants/speech.constants';
import { VoiceStatusKeys } from '../constants/speech-voices.constants';
import { VoiceStatus } from '../models/speech/voice-status.interface';

const REASON_KEYS: Readonly<Record<string, string>> = {
  [SynthesisFailure.VOICE_NOT_INSTALLED]: SpeechVoiceErrorKeys.VOICE_NOT_INSTALLED,
  [SpeechFailureKind.MODELS_INSTALLING]: SpeechModelKeys.INSTALLING,
  [SpeechFailureKind.MODELS_INSTALL_RETRYING]: SpeechModelKeys.RETRYING,
  [SpeechFailureKind.UNREACHABLE]: VoiceStatusKeys.UNREACHABLE,
  [SpeechFailureKind.REFUSED]: VoiceStatusKeys.REFUSED,
  [SpeechFailureKind.BAD_ANSWER]: VoiceStatusKeys.REFUSED,
};

export function voiceStatusTextKey(status: VoiceStatus | null): string {
  if (status === null) return VoiceStatusKeys.UNKNOWN;
  if (status.ready) return VoiceStatusKeys.READY;
  return (status.reason === null ? undefined : REASON_KEYS[status.reason]) ?? VoiceStatusKeys.NOT_CONFIGURED;
}
