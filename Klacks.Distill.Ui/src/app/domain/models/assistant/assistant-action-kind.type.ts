// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What an action of the assistant changes, as the API names it (AssistantActionKind).
 */
export type AssistantActionKind =
  | 'FetchNow'
  | 'NotesDone'
  | 'NotesKeptOpen'
  | 'DailyTokenLimit'
  | 'NoteLanguage'
  | 'SpokenReplies'
  | 'ReplyVoice'
  | 'AutomaticReading'
  | 'ReadingInterval';
