// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AssistantActionCard } from '../models/assistant/assistant-action-card.interface';
import { actionCardOf, actionStateKey, actionTextKey, mergedCard, stateOfOutcome } from './assistant-action.helper';

const card = (change: Partial<AssistantActionCard>): AssistantActionCard => ({
  pendingId: null,
  logId: null,
  kind: 'FetchNow',
  state: 'pending',
  count: 0,
  notes: [],
  value: null,
  before: null,
  canUndo: false,
  ...change,
});

describe('assistant action helper', () => {
  it('reads a card with its notes and drops notes of the wrong shape', () => {
    const read = actionCardOf(
      {
        pendingId: 'p',
        kind: 'NotesDone',
        count: 2,
        value: 'true',
        before: null,
        notes: [{ id: 'a', topic: 'Rechnung' }, { id: 1 }, 'x'],
        canUndo: false,
      },
      'pending',
    );

    expect(read).toEqual(card({ pendingId: 'p', kind: 'NotesDone', count: 2, value: 'true', notes: [{ id: 'a', topic: 'Rechnung' }] }));
  });

  it.each([null, 'x', [], { kind: 'Unknown', count: 0 }, { kind: 'FetchNow' }, { kind: 'FetchNow', count: -1 }, { kind: 'FetchNow', count: 1.5 }])(
    'gives null for data of the wrong shape: %j',
    (data) => {
      expect(actionCardOf(data, 'pending')).toBeNull();
    },
  );

  it('maps the outcomes of the API to card states and anything else to failed', () => {
    expect(stateOfOutcome('Executed')).toBe('executed');
    expect(stateOfOutcome('AlreadyRunning')).toBe('executed');
    expect(stateOfOutcome('NothingToChange')).toBe('unchanged');
    expect(stateOfOutcome('Cancelled')).toBe('cancelled');
    expect(stateOfOutcome('ChangedMeanwhile')).toBe('changed-meanwhile');
    expect(stateOfOutcome('TargetGone')).toBe('target-gone');
    expect(stateOfOutcome('Refused')).toBe('refused');
    expect(stateOfOutcome('Failed')).toBe('failed');
    expect(stateOfOutcome('toString')).toBe('failed');
    expect(stateOfOutcome(3)).toBe('failed');
  });

  it('describes a daily token limit of 0 as AI off and the flags by their value', () => {
    expect(actionTextKey(card({ kind: 'DailyTokenLimit', value: '0' }))).toBe('assistant.action.text.ai-off');
    expect(actionTextKey(card({ kind: 'DailyTokenLimit', value: '5000' }))).toBe('assistant.action.text.daily-token-limit');
    expect(actionTextKey(card({ kind: 'NotesDone', value: 'false' }))).toBe('assistant.action.text.notes-not-done');
    expect(actionTextKey(card({ kind: 'NotesKeptOpen', value: 'true' }))).toBe('assistant.action.text.notes-kept-open');
    expect(actionTextKey(card({ kind: 'SpokenReplies', value: 'false' }))).toBe('assistant.action.text.spoken-replies-off');
    expect(actionTextKey(card({ kind: 'AutomaticReading', value: 'true' }))).toBe('assistant.action.text.automatic-reading-on');
    expect(actionTextKey(card({ kind: 'AutomaticReading', value: 'false' }))).toBe('assistant.action.text.automatic-reading-off');
    expect(actionTextKey(card({ kind: 'ReadingInterval', value: '60' }))).toBe('assistant.action.text.reading-interval');
    expect(actionStateKey(card({ state: 'changed-meanwhile' }))).toBe('assistant.action.state.changed-meanwhile');
  });

  it('lays a later state over a card and keeps what the later one does not carry', () => {
    const waiting = card({ pendingId: 'p', kind: 'NotesDone', count: 1, value: 'true', before: 'false', notes: [{ id: 'n', topic: 'T' }] });

    expect(mergedCard(waiting, card({ kind: 'NotesDone', state: 'cancelled' }))).toEqual({ ...waiting, state: 'cancelled' });
    expect(mergedCard(waiting, card({ kind: 'NotesDone', state: 'executed', logId: 'l', canUndo: true }))).toEqual({
      ...waiting,
      state: 'executed',
      logId: 'l',
      canUndo: true,
    });
  });
});
