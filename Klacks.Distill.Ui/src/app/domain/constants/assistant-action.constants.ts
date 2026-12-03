// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keys and codes of the assistant's action cards: the translation key of the card question that is read aloud after the answer, the
 * pause in front of it, and the codes of the action routes that end the undo offer of a card.
 */
export const ASSISTANT_ACTION_QUESTION_KEY = 'assistant.action.question';

export const ASSISTANT_ACTION_SPOKEN_PAUSE = String.fromCharCode(10).repeat(2);

export const AssistantActionErrorCodes = {
  CHANGED_MEANWHILE: 'ChangedMeanwhile',
  NOT_UNDOABLE: 'NotUndoable',
  ACTION_NOT_FOUND: 'ActionNotFound',
} as const;
