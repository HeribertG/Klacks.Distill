// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Counts the notes with a deadline that is past or today, by the same rule as the note cards (deadlineState with the local
 * calendar day of the browser). When the API has more notes with a deadline than it listed, the counts cover only the
 * listed ones ("partial").
 * @param page - The notes with a deadline as the API listed them
 * @param nowMs - The current time in milliseconds since 1970
 */
import { DeadlineCounts } from '../models/dashboard/deadline-counts.interface';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { PagedList } from '../models/shared/paged-list.interface';
import { deadlineState } from './deadline-state.helper';

export function countDeadlines(page: PagedList<NoteListItem>, nowMs: number): DeadlineCounts {
  let overdue = 0;
  let today = 0;
  for (const note of page.items) {
    if (!note.deadline) continue;
    const state = deadlineState(note.deadline, nowMs);
    if (state === 'overdue') overdue++;
    if (state === 'today') today++;
  }
  return { overdue, today, partial: page.totalCount > page.items.length };
}
