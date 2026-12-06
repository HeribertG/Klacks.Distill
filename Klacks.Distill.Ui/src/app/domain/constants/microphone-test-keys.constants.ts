// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DiagnosticId } from '../models/speech/diagnostic-id.type';
import { MicrophoneFailure } from '../models/speech/microphone-failure.type';

export const MicrophoneCheckKeys = {
  PENDING: 'settings.speech.microphone.check.pending',
  RUNNING: 'settings.speech.microphone.check.running',
  SKIPPED: 'settings.speech.microphone.check.skipped',
  SECURE_OK: 'settings.speech.microphone.check.secure-ok',
  SECURE_FAILED: 'settings.speech.microphone.check.secure-failed',
  MEDIA_OK: 'settings.speech.microphone.check.media-ok',
  MEDIA_FAILED: 'settings.speech.microphone.check.media-failed',
  MICROPHONE_OK: 'settings.speech.microphone.check.microphone-ok',
  SPEECH_NOT_CONFIGURED: 'settings.speech.microphone.check.speech-not-configured',
} as const;

export const MICROPHONE_CHECK_FAILURE_KEYS: Readonly<Record<MicrophoneFailure, string>> = {
  denied: 'settings.speech.microphone.check.microphone-denied',
  'no-device': 'settings.speech.microphone.check.microphone-none',
  failed: 'settings.speech.microphone.check.microphone-failed',
};

export const MICROPHONE_RECORD_FAILURE_KEYS: Readonly<Record<MicrophoneFailure, string>> = {
  denied: 'settings.speech.microphone.record.denied',
  'no-device': 'settings.speech.microphone.record.no-device',
  failed: 'settings.speech.microphone.record.failed',
};

export const MicrophoneRecordKeys = {
  NOTHING_RECORDED: 'settings.speech.microphone.record.nothing',
  PLAYBACK_FAILED: 'settings.speech.microphone.record.play-failed',
  LOST: 'settings.speech.microphone.record.lost',
} as const;

export const MICROPHONE_CHECK_NAME_KEYS: Readonly<Record<DiagnosticId, string>> = {
  'secure-context': 'settings.speech.microphone.check.name-secure-context',
  'media-devices': 'settings.speech.microphone.check.name-media-devices',
  microphone: 'settings.speech.microphone.check.name-microphone',
  speech: 'settings.speech.microphone.check.name-speech',
};
