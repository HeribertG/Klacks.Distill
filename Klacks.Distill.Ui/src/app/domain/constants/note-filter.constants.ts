// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteKind } from '../models/notes/note-kind.type';
import { NoteSort } from '../models/notes/note-sort.type';

export const IMPORTANCE_OPTIONS = [1, 2, 3, 4, 5] as const;
export const NOTE_KINDS: readonly NoteKind[] = ['Request', 'Reply', 'Notification'];
export const NOTE_SORTS: readonly NoteSort[] = ['Importance', 'Received'];
export const DEFAULT_NOTE_SORT: NoteSort = 'Importance';
export const NEWEST_NOTE_SORT: NoteSort = 'Received';

export const DEADLINE_YES_VALUE = 'yes';
export const DEADLINE_NO_VALUE = 'no';
export const READ_OR_MOVED_VALUE = 'yes';

export const NOTE_FILTER_QUERY = {
  importance: 'importance',
  kind: 'kind',
  account: 'account',
  deadline: 'deadline',
  sort: 'sort',
  state: 'state',
  older: 'older',
  readOrMoved: 'read',
} as const;
