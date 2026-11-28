// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteSort } from '../../../domain/models/notes/note-sort.type';

export const NOTE_SORT_KEYS: Readonly<Record<NoteSort, string>> = {
  Importance: 'notes.sort.importance',
  Received: 'notes.sort.received',
};

export const ANY_OPTION_VALUE = '';
export const SUMMARY_SHOWN_PARTS = 2;
