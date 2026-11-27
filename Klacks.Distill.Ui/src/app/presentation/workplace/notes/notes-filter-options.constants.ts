// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteSort } from '../../../domain/models/notes/note-sort.type';

export const NOTE_SORT_KEYS: Readonly<Record<NoteSort, string>> = {
  Importance: 'notes.sort.importance',
  Received: 'notes.sort.received',
};

export const ANY_OPTION_VALUE = '';
export const SUMMARY_SHOWN_PARTS = 2;

export const HIGH_IMPORTANCE_FROM = 4;
export const MID_IMPORTANCE_FROM = 3;
export const IMPORTANCE_CLASS_HIGH = 'importance-high';
export const IMPORTANCE_CLASS_MID = 'importance-mid';
export const IMPORTANCE_CLASS_LOW = 'importance-low';
