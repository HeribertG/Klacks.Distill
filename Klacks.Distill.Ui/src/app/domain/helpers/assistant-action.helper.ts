// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and describes the action cards of the assistant. actionCardOf reads the data of an action_proposed or action_result event or of
 * a route answer and gives null for anything of the wrong shape (an unknown kind, a missing count); stateOfOutcome maps the outcome the
 * API names to the state of the card; actionTextKey and actionStateKey give the translation keys of what the card does and where it
 * stands; a daily token limit of 0 is described as "AI off"; mergedCard lays a later state of a card over the earlier one and keeps
 * what the later one does not carry (a cancel result has no notes or values).
 * @param data - The parsed JSON of the event or the answer
 * @param state - The state of a card read from an action_proposed event or a route answer
 */
import { AssistantActionCard } from '../models/assistant/assistant-action-card.interface';
import { AssistantActionCardState } from '../models/assistant/assistant-action-card-state.type';
import { AssistantActionKind } from '../models/assistant/assistant-action-kind.type';
import { AssistantActionNote } from '../models/assistant/assistant-action-note.interface';

const KINDS: readonly AssistantActionKind[] = [
  'FetchNow',
  'NotesDone',
  'NotesKeptOpen',
  'DailyTokenLimit',
  'NoteLanguage',
  'SpokenReplies',
  'ReplyVoice',
  'AutomaticReading',
  'ReadingInterval',
];

const OUTCOME_STATES: Readonly<Record<string, AssistantActionCardState>> = {
  Executed: 'executed',
  AlreadyRunning: 'executed',
  NothingToChange: 'unchanged',
  Cancelled: 'cancelled',
  ChangedMeanwhile: 'changed-meanwhile',
  TargetGone: 'target-gone',
  Refused: 'refused',
};

const TRUE_VALUE = 'true';
const AI_OFF_VALUE = '0';
const TEXT_KEY_PREFIX = 'assistant.action.text.';
const STATE_KEY_PREFIX = 'assistant.action.state.';

const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);
const textOrNull = (value: unknown): string | null => (typeof value === 'string' ? value : null);
const isKind = (value: unknown): value is AssistantActionKind => typeof value === 'string' && (KINDS as readonly string[]).includes(value);
const isNote = (value: unknown): value is AssistantActionNote =>
  isRecord(value) && typeof value['id'] === 'string' && typeof value['topic'] === 'string';

export function stateOfOutcome(outcome: unknown): AssistantActionCardState {
  return typeof outcome === 'string' && Object.hasOwn(OUTCOME_STATES, outcome) ? OUTCOME_STATES[outcome] : 'failed';
}

export function actionCardOf(data: unknown, state: AssistantActionCardState | null): AssistantActionCard | null {
  if (!isRecord(data) || !isKind(data['kind'])) return null;
  const count = data['count'];
  if (typeof count !== 'number' || !Number.isInteger(count) || count < 0) return null;
  const notes = Array.isArray(data['notes']) ? data['notes'].filter(isNote).map((note) => ({ id: note.id, topic: note.topic })) : [];
  return {
    pendingId: textOrNull(data['pendingId']),
    logId: textOrNull(data['logId']),
    kind: data['kind'],
    state: state ?? stateOfOutcome(data['outcome']),
    count,
    notes,
    value: textOrNull(data['value']),
    before: textOrNull(data['before']),
    canUndo: data['canUndo'] === true,
  };
}

export function actionTextKey(card: AssistantActionCard): string {
  const on = card.value === TRUE_VALUE;
  switch (card.kind) {
    case 'FetchNow':
      return TEXT_KEY_PREFIX + 'fetch-now';
    case 'NotesDone':
      return TEXT_KEY_PREFIX + (on ? 'notes-done' : 'notes-not-done');
    case 'NotesKeptOpen':
      return TEXT_KEY_PREFIX + (on ? 'notes-kept-open' : 'notes-not-kept-open');
    case 'DailyTokenLimit':
      return TEXT_KEY_PREFIX + (card.value === AI_OFF_VALUE ? 'ai-off' : 'daily-token-limit');
    case 'NoteLanguage':
      return TEXT_KEY_PREFIX + 'note-language';
    case 'SpokenReplies':
      return TEXT_KEY_PREFIX + (on ? 'spoken-replies-on' : 'spoken-replies-off');
    case 'ReplyVoice':
      return TEXT_KEY_PREFIX + 'reply-voice';
    case 'AutomaticReading':
      return TEXT_KEY_PREFIX + (on ? 'automatic-reading-on' : 'automatic-reading-off');
    case 'ReadingInterval':
      return TEXT_KEY_PREFIX + 'reading-interval';
  }
}

export function mergedCard(old: AssistantActionCard, next: AssistantActionCard): AssistantActionCard {
  return {
    ...next,
    pendingId: next.pendingId ?? old.pendingId,
    logId: next.logId ?? old.logId,
    notes: next.notes.length > 0 ? next.notes : old.notes,
    count: next.count > 0 ? next.count : old.count,
    value: next.value ?? old.value,
    before: next.before ?? old.before,
  };
}

export function actionStateKey(card: AssistantActionCard): string {
  return STATE_KEY_PREFIX + card.state;
}
