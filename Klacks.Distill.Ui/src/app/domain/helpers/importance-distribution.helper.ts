// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Splits notes into high, middle and low importance by the one rule of the importance badges (importanceClassOf).
 * @param notes - The notes to split, for the dashboard the new ones
 */
import { IMPORTANCE_CLASS_HIGH, IMPORTANCE_CLASS_MID } from '../constants/importance.constants';
import { ImportanceDistribution } from '../models/dashboard/importance-distribution.interface';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { importanceClassOf } from './importance-class.helper';

export function distributeByImportance(notes: readonly NoteListItem[]): ImportanceDistribution {
  let high = 0;
  let mid = 0;
  let low = 0;
  for (const note of notes) {
    const level = importanceClassOf(note.importance);
    if (level === IMPORTANCE_CLASS_HIGH) high++;
    else if (level === IMPORTANCE_CLASS_MID) mid++;
    else low++;
  }
  return { high, mid, low };
}
