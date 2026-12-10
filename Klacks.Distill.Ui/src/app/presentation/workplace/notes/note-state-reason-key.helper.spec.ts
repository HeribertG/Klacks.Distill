// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteStateReason } from '../../../domain/models/notes/note-state-reason.type';
import { SourceReadState } from '../../../domain/models/notes/source-read-state.type';
import { noteStateReasonKey } from './note-state-reason-key.helper';

describe('noteStateReasonKey', () => {
  it.each<[NoteStateReason, string]>([
    ['DoneByYou', 'notes.state.reason.done-by-you'],
    ['KeptOpenByYou', 'notes.state.reason.kept-open-by-you'],
    ['HeldByAction', 'notes.state.reason.held-by-action'],
    ['HeldByDeadline', 'notes.state.reason.held-by-deadline'],
    ['ReadInSource', 'notes.state.reason.read'],
  ])('gives for %s the key %s', (stateReason, key) => {
    expect(noteStateReasonKey({ stateReason, sourceReadState: 'Read' })).toBe(key);
  });

  it.each<[NoteStateReason, SourceReadState, string]>([
    ['HeldByAction', 'Gone', 'notes.state.reason.held-by-action-gone'],
    ['HeldByDeadline', 'Gone', 'notes.state.reason.held-by-deadline-gone'],
    ['HeldByAction', 'Read', 'notes.state.reason.held-by-action'],
    ['HeldByDeadline', 'Read', 'notes.state.reason.held-by-deadline'],
    ['GoneFromInbox', 'Gone', 'notes.state.reason.moved'],
    ['KeptOpenByYou', 'Gone', 'notes.state.reason.kept-open-by-you'],
    ['DeletedInSource', 'Deleted', 'notes.state.reason.deleted'],
    ['AnsweredInSource', 'Gone', 'notes.state.reason.answered'],
    ['AnsweredInSource', 'Read', 'notes.state.reason.answered'],
    ['AnsweredTaskOpen', 'Gone', 'notes.state.reason.answered-task-open'],
    ['AnsweredTaskOpen', 'Unread', 'notes.state.reason.answered-task-open'],
  ])('gives for %s of a mail whose read state is %s the key %s', (stateReason, sourceReadState, key) => {
    expect(noteStateReasonKey({ stateReason, sourceReadState })).toBe(key);
  });

  it.each<[string | null]>([[null], ['Archived'], ['__proto__']])('gives no badge for %s', (stateReason) => {
    expect(noteStateReasonKey({ stateReason: stateReason as NoteStateReason | null, sourceReadState: 'Read' })).toBeNull();
  });
});
