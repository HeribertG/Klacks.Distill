// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const SpeechErrorKeys = {
  NOT_CONFIGURED: 'speech.error.not-configured',
  BUSY: 'speech.error.busy',
  UNREACHABLE: 'speech.error.unreachable',
  REFUSED: 'speech.error.refused',
  BAD_ANSWER: 'speech.error.bad-answer',
  TOO_LARGE: 'speech.error.too-large',
  REJECTED: 'speech.error.rejected',
} as const;

export const SpeechVoiceErrorKeys = {
  NOT_CONFIGURED: 'speech.voice-error.not-configured',
  VOICE_NOT_INSTALLED: 'speech.voice-error.voice-not-installed',
  BUSY: 'speech.voice-error.busy',
  UNREACHABLE: 'speech.voice-error.unreachable',
  REFUSED: 'speech.voice-error.refused',
  BAD_ANSWER: 'speech.voice-error.bad-answer',
  REJECTED: 'speech.voice-error.rejected',
} as const;

export const SpeechSaveErrorKeys = {
  ENGINE: 'speech.save-error.engine',
  ADDRESS: 'speech.save-error.address',
  ADDRESS_REQUIRED: 'speech.save-error.address-required',
  ADDRESS_TOO_LONG: 'speech.save-error.address-too-long',
  KEY_TOO_LONG: 'speech.save-error.key-too-long',
  VOICE: 'speech.save-error.voice',
  INVALID: 'speech.save-error.invalid',
  TOO_LARGE: 'speech.save-error.too-large',
} as const;

export const SPEECH_ADDRESS_ERROR_KEYS: readonly string[] = [
  SpeechSaveErrorKeys.ADDRESS,
  SpeechSaveErrorKeys.ADDRESS_REQUIRED,
  SpeechSaveErrorKeys.ADDRESS_TOO_LONG,
];

export const SpeechStatusKeys = {
  READY: 'speech.status.ready',
  NOT_CONFIGURED: 'speech.status.not-configured',
  UNREACHABLE: 'speech.status.unreachable',
  REFUSED: 'speech.status.refused',
} as const;
