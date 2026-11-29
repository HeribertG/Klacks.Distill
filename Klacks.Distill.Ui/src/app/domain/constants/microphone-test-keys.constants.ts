// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DiagnosticId } from '../models/speech/diagnostic-id.type';
import { MicrophoneFailure } from '../models/speech/microphone-failure.type';

export const MicrophoneCheckKeys = {
  PENDING: 'profile.microphone.check.pending',
  RUNNING: 'profile.microphone.check.running',
  SKIPPED: 'profile.microphone.check.skipped',
  SECURE_OK: 'profile.microphone.check.secure-ok',
  SECURE_FAILED: 'profile.microphone.check.secure-failed',
  MEDIA_OK: 'profile.microphone.check.media-ok',
  MEDIA_FAILED: 'profile.microphone.check.media-failed',
  MICROPHONE_OK: 'profile.microphone.check.microphone-ok',
  SPEECH_NOT_CONFIGURED: 'profile.microphone.check.speech-not-configured',
} as const;

export const MICROPHONE_CHECK_FAILURE_KEYS: Readonly<Record<MicrophoneFailure, string>> = {
  denied: 'profile.microphone.check.microphone-denied',
  'no-device': 'profile.microphone.check.microphone-none',
  failed: 'profile.microphone.check.microphone-failed',
};

export const MICROPHONE_RECORD_FAILURE_KEYS: Readonly<Record<MicrophoneFailure, string>> = {
  denied: 'profile.microphone.record.denied',
  'no-device': 'profile.microphone.record.no-device',
  failed: 'profile.microphone.record.failed',
};

export const MicrophoneRecordKeys = {
  NOTHING_RECORDED: 'profile.microphone.record.nothing',
  PLAYBACK_FAILED: 'profile.microphone.record.play-failed',
  LOST: 'profile.microphone.record.lost',
} as const;

export const MICROPHONE_CHECK_NAME_KEYS: Readonly<Record<DiagnosticId, string>> = {
  'secure-context': 'profile.microphone.check.name-secure-context',
  'media-devices': 'profile.microphone.check.name-media-devices',
  microphone: 'profile.microphone.check.name-microphone',
  speech: 'profile.microphone.check.name-speech',
};
