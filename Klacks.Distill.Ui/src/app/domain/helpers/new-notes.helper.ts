// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Counts the notes that are new since the mark of the dashboard, from the newest page of the notes (sorted by the received
 * time, newest first): a note is new when its message was received after the mark. When every note of the page is new and
 * the API has more, the count is only a lower bound ("more"). The top notes are the most important of the new ones, the
 * newer first among equal importance. "New" goes by the received time of the message, not by when the note was made.
 * newNotesOf is the one rule of "new" for every count of the dashboard (importance, accounts).
 * @param page - The newest notes as the API listed them
 * @param sinceMs - The mark in milliseconds since 1970
 * @param fresh - The new notes of that page (newNotesOf), so "new" is decided once
 */
import { DASHBOARD_TOP_NOTE_COUNT } from '../constants/dashboard.constants';
import { NewNotesSummary } from '../models/dashboard/new-notes-summary.interface';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { PagedList } from '../models/shared/paged-list.interface';
import { parseTimestamp } from './date-format.helper';

const receivedMs = (note: NoteListItem): number => parseTimestamp(note.receivedUtc)?.getTime() ?? Number.NaN;

const byImportanceThenNewest = (a: NoteListItem, b: NoteListItem): number =>
  b.importance - a.importance || receivedMs(b) - receivedMs(a);

export function newNotesOf(page: PagedList<NoteListItem>, sinceMs: number): readonly NoteListItem[] {
  return page.items.filter((note) => receivedMs(note) > sinceMs);
}

export function summarizeNewNotes(page: PagedList<NoteListItem>, fresh: readonly NoteListItem[]): NewNotesSummary {
  return {
    count: fresh.length,
    more: fresh.length > 0 && fresh.length === page.items.length && page.totalCount > page.items.length,
    top: [...fresh].sort(byImportanceThenNewest).slice(0, DASHBOARD_TOP_NOTE_COUNT),
  };
}
