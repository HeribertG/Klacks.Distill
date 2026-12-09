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

export const SpeechModelKeys = {
  INSTALLING: 'speech.models.installing',
  RETRYING: 'speech.models.retrying',
} as const;

export const SpeechSaveErrorKeys = {
  ENGINE: 'speech.save-error.engine',
  VOICE: 'speech.save-error.voice',
  INVALID: 'speech.save-error.invalid',
  TOO_LARGE: 'speech.save-error.too-large',
} as const;

export const SpeechStatusKeys = {
  READY: 'speech.status.ready',
  NOT_CONFIGURED: 'speech.status.not-configured',
  UNREACHABLE: 'speech.status.unreachable',
  REFUSED: 'speech.status.refused',
} as const;
