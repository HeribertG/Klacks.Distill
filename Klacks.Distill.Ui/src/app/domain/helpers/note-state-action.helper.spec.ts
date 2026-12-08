// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteAction } from '../models/notes/note-action.type';
import { NoteStateFilter } from '../models/notes/note-state-filter.type';
import { NoteState } from '../models/notes/note-state.type';
import { leavesStateTab, noteActionsFor } from './note-state-action.helper';

describe('noteActionsFor', () => {
  it.each<[NoteState, string | null, NoteAction[]]>([
    ['Open', null, ['done', 'keep-open']],
    ['Open', '2026-11-28T09:00:00Z', ['done', 'release']],
    ['SteppedBack', null, ['done', 'keep-open']],
    ['Done', null, ['reopen']],
    ['Done', '2026-11-28T09:00:00Z', ['reopen']],
  ])('offers for a %s note kept open since %s the buttons %o', (state, keptOpenUtc, actions) => {
    expect(noteActionsFor({ state, keptOpenUtc })).toEqual(actions);
  });
});

describe('leavesStateTab', () => {
  it.each<[NoteStateFilter, NoteAction, boolean]>([
    ['Open', 'done', true],
    ['SteppedBack', 'done', true],
    ['Done', 'done', false],
    ['All', 'done', false],
    ['Done', 'reopen', true],
    ['SteppedBack', 'reopen', false],
    ['Open', 'reopen', false],
    ['All', 'reopen', false],
    ['SteppedBack', 'keep-open', true],
    ['Done', 'keep-open', true],
    ['Open', 'keep-open', false],
    ['All', 'keep-open', false],
    ['Open', 'release', false],
    ['SteppedBack', 'release', false],
    ['All', 'release', false],
  ])('in the list of the state %s, %s moves the note out: %s', (tab, action, leaves) => {
    expect(leavesStateTab(tab, action)).toBe(leaves);
  });
});
