// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Remembers the filter of the notes page (importance, kind, account, deadline, age, "read, moved or deleted", order and the state
 * tab) while the app runs, so leaving the notes page and coming back keeps it. It lives in memory only: a reload or another device
 * starts without it (owner decision 2026-12-10). The search term belongs to the header search and is not remembered.
 * @param remembered - The filter as query values of the address; null while nothing differs from the defaults
 */
import { Injectable } from '@angular/core';
import { noteFilterQuery, QueryValues } from '../../domain/helpers/note-filter-query.helper';
import { NoteFilterSelection } from '../../domain/models/notes/note-filter-selection.type';

@Injectable({ providedIn: 'root' })
export class NotesFilterMemoryService {
  private remembered: QueryValues | null = null;

  remember(selection: NoteFilterSelection): void {
    const { search: _search, ...filter } = selection;
    const query = noteFilterQuery(filter);
    this.remembered = Object.values(query).some((value) => value !== null) ? query : null;
  }

  recall(): QueryValues | null {
    return this.remembered === null ? null : { ...this.remembered };
  }
}
