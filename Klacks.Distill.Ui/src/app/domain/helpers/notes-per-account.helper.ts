// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Counts notes per source account id.
 * @param notes - The notes to count, for the dashboard the new ones
 */
import { NoteListItem } from '../models/notes/note-list-item.interface';

export function countNotesPerAccount(notes: readonly NoteListItem[]): ReadonlyMap<string, number> {
  const counts = new Map<string, number>();
  for (const note of notes) counts.set(note.sourceAccountId, (counts.get(note.sourceAccountId) ?? 0) + 1);
  return counts;
}
