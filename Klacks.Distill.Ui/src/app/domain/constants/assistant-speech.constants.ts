// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const AssistantSpeech = {
  MIN_SENTENCE_CHARS: 24,
  MAX_SENTENCE_CHARS: 400,
  SENTENCE_GAP_MS: 120,
  RECORDING_SECONDS: 30,
} as const;

export const PSEUDONYM_TOKEN_PREFIXES = ['NAME', 'MAIL', 'TEL', 'URL', 'IBAN', 'AHV', 'REF'] as const;

export const SENTENCE_END_CHARACTERS = '.!?\u2026\n';
export const SENTENCE_CLOSING_CHARACTERS = '"\')]\u00bb\u201d\u2019';

export const AssistantMicrophoneKeys = {
  NOTHING_RECOGNISED: 'assistant.microphone.nothing-recognised',
} as const;
