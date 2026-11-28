// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Counts the notes that are new since the mark of the dashboard, from the newest page of the notes (sorted by the received
 * time, newest first): a note is new when its message was received after the mark. When every note of the page is new and
 * the API has more, the count is only a lower bound ("more"). The top notes are the most important of the new ones, the
 * newer first among equal importance. "New" goes by the received time of the message, not by when the note was made.
 * @param page - The newest notes as the API listed them
 * @param sinceMs - The mark in milliseconds since 1970
 */
import { DASHBOARD_TOP_NOTE_COUNT } from '../constants/dashboard.constants';
import { HIGH_IMPORTANCE_FROM } from '../constants/importance.constants';
import { NewNotesSummary } from '../models/dashboard/new-notes-summary.interface';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { PagedList } from '../models/shared/paged-list.interface';
import { parseTimestamp } from './date-format.helper';

const receivedMs = (note: NoteListItem): number => parseTimestamp(note.receivedUtc)?.getTime() ?? Number.NaN;

const byImportanceThenNewest = (a: NoteListItem, b: NoteListItem): number =>
  b.importance - a.importance || receivedMs(b) - receivedMs(a);

export function summarizeNewNotes(page: PagedList<NoteListItem>, sinceMs: number): NewNotesSummary {
  const fresh = page.items.filter((note) => receivedMs(note) > sinceMs);
  return {
    count: fresh.length,
    more: fresh.length > 0 && fresh.length === page.items.length && page.totalCount > page.items.length,
    highCount: fresh.filter((note) => note.importance >= HIGH_IMPORTANCE_FROM).length,
    top: [...fresh].sort(byImportanceThenNewest).slice(0, DASHBOARD_TOP_NOTE_COUNT),
  };
}
