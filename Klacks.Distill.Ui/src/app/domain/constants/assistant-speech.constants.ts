// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const AssistantSpeech = {
  MIN_SENTENCE_CHARS: 24,
  MAX_SENTENCE_CHARS: 400,
  SENTENCE_GAP_MS: 120,
  RECORDING_SECONDS: 30,
  LISTEN_LINGER_MS: 500,
  AUDIO_RESUME_WAIT_MS: 400,
} as const;

export const SpeechPause = {
  DEFAULT_MS: 1000,
  MIN_MS: 500,
  MAX_MS: 3000,
  STEP_MS: 100,
} as const;

export const VoiceActivity = {
  ONSET_RMS: 0.01,
  RELEASE_FACTOR: 0.35,
  PRE_ROLL_MS: 400,
  BARGE_IN_THRESHOLD_FACTOR: 2.5,
  BARGE_IN_RELEASE_FACTOR: 1,
  BARGE_IN_MIN_SPEECH_MS: 400,
} as const;

export const BargeInSetting = {
  ON: 'on',
  OFF: 'off',
} as const;

export const PSEUDONYM_TOKEN_PREFIXES = ['NAME', 'MAIL', 'TEL', 'URL', 'IBAN', 'AHV', 'REF'] as const;

export const SENTENCE_END_CHARACTERS = '.!?\u2026\n';
export const SENTENCE_CLOSING_CHARACTERS = '"\')]\u00bb\u201d\u2019';

export const AssistantMicrophoneKeys = {
  NOTHING_RECOGNISED: 'assistant.microphone.nothing-recognised',
} as const;
