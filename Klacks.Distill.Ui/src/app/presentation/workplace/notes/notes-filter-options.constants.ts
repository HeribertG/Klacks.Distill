// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteKind } from '../../../domain/models/notes/note-kind.type';
import { NoteSort } from '../../../domain/models/notes/note-sort.type';

export const IMPORTANCE_OPTIONS = [1, 2, 3, 4, 5] as const;
export const NOTE_KINDS: readonly NoteKind[] = ['Request', 'Reply', 'Notification'];
export const NOTE_SORTS: readonly NoteSort[] = ['Importance', 'Received'];

export const NOTE_SORT_KEYS: Readonly<Record<NoteSort, string>> = {
  Importance: 'notes.sort.importance',
  Received: 'notes.sort.received',
};

export const ANY_OPTION_VALUE = '';
export const DEADLINE_YES_VALUE = 'yes';
export const DEADLINE_NO_VALUE = 'no';

export const HIGH_IMPORTANCE_FROM = 4;
export const MID_IMPORTANCE_FROM = 3;
export const IMPORTANCE_CLASS_HIGH = 'importance-high';
export const IMPORTANCE_CLASS_MID = 'importance-mid';
export const IMPORTANCE_CLASS_LOW = 'importance-low';
