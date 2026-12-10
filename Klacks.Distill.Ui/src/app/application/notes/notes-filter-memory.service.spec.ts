// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DEFAULT_NOTE_SORT } from '../../domain/constants/note-filter.constants';
import { DEFAULT_NOTE_STATE } from '../../domain/constants/note-state.constants';
import { NoteFilterSelection } from '../../domain/models/notes/note-filter-selection.type';
import { NotesFilterMemoryService } from './notes-filter-memory.service';

const DEFAULTS: NoteFilterSelection = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  olderThanDays: null,
  state: DEFAULT_NOTE_STATE,
  readOrMoved: false,
  sort: DEFAULT_NOTE_SORT,
  search: '',
};

describe('NotesFilterMemoryService', () => {
  it('recalls nothing before anything differs from the defaults', () => {
    const memory = new NotesFilterMemoryService();
    memory.remember(DEFAULTS);

    expect(memory.recall()).toBeNull();
  });

  it('recalls the filter, tab and order as query values, without the search term', () => {
    const memory = new NotesFilterMemoryService();
    memory.remember({ ...DEFAULTS, kind: 'Reply', hasDeadline: true, state: 'Done', sort: 'Received', search: 'anna' });

    const recalled = memory.recall();
    expect(recalled).toMatchObject({ kind: 'Reply', deadline: 'yes', state: 'Done', sort: 'Received', importance: null });
    expect(recalled).not.toHaveProperty('q');
  });

  it('forgets the filter when the defaults are chosen again', () => {
    const memory = new NotesFilterMemoryService();
    memory.remember({ ...DEFAULTS, kind: 'Reply' });
    memory.remember(DEFAULTS);

    expect(memory.recall()).toBeNull();
  });
});
