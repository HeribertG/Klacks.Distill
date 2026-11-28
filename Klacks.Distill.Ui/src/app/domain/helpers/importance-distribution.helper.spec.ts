// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dashboardNote } from '../../testing/dashboard.testing';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { distributeByImportance } from './importance-distribution.helper';

const withImportance = (importance: number): NoteListItem => dashboardNote(`n${importance}`, '2026-11-28T10:00:00Z', { importance });

describe('distributeByImportance', () => {
  it('splits by the rule of the badges: 4-5 high, 3 middle, below low', () => {
    expect(distributeByImportance([5, 4, 3, 3, 2, 1].map(withImportance))).toEqual({ high: 2, mid: 2, low: 2 });
  });

  it('gives zeros without notes', () => {
    expect(distributeByImportance([])).toEqual({ high: 0, mid: 0, low: 0 });
  });
});
