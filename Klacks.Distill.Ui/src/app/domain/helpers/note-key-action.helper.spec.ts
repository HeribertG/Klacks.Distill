// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteAction } from '../models/notes/note-action.type';
import { NoteState } from '../models/notes/note-state.type';
import { NoteStateKeyCommand } from '../models/notes/note-state-key-command.type';
import { noteActionForKey } from './note-key-action.helper';

const KEPT = '2026-11-28T09:00:00Z';

describe('noteActionForKey', () => {
  it.each<[NoteState, string | null, NoteStateKeyCommand, NoteAction | null]>([
    ['Open', null, 'done', 'done'],
    ['Open', null, 'reopen', null],
    ['Open', null, 'pin', 'keep-open'],
    ['Open', KEPT, 'pin', 'release'],
    ['Open', KEPT, 'done', 'done'],
    ['SteppedBack', null, 'done', 'done'],
    ['SteppedBack', null, 'reopen', 'keep-open'],
    ['SteppedBack', null, 'pin', 'keep-open'],
    ['Done', null, 'done', null],
    ['Done', null, 'reopen', 'reopen'],
    ['Done', KEPT, 'pin', null],
  ])('a %s note kept open since %s takes %s as %s', (state, keptOpenUtc, command, action) => {
    expect(noteActionForKey({ state, keptOpenUtc }, command)).toBe(action);
  });
});
