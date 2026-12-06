// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const StorageKeys = {
  LANGUAGE: 'distill.language',
  THEME: 'distill.theme',
  NOTES_SEEN_UNTIL: 'distill.notesSeenUntilUtc',
  AUDIO_INPUT_DEVICE: 'distill.audio-input-device',
  SPEECH_PAUSE_MS: 'distill.speech-pause-ms',
  BARGE_IN: 'distill.barge-in',
  ASSISTANT_BAR_OFFSET: 'distill.assistant-bar-offset',
  ASSISTANT_BAR_COLLAPSED: 'distill.assistant-bar-collapsed',
  NOTE_LANGUAGE_ALIGNED: 'distill.noteLanguageAligned',
  GREETING_VARIANT: 'distill.greetingVariant',
  EXPANDED_EXPLANATIONS: 'distill.expandedExplanations',
} as const;
