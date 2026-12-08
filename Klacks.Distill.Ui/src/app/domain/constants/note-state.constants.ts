// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BulkDoneState } from '../models/notes/bulk-done-state.type';
import { NoteAction } from '../models/notes/note-action.type';
import { NoteStateFilter } from '../models/notes/note-state-filter.type';
import { NoteStateTab } from '../models/notes/note-state-tab.type';

export const NOTE_STATE_OPEN: NoteStateTab = 'Open';
export const NOTE_STATE_DONE: NoteStateTab = 'Done';
export const NOTE_STATE_ALL: NoteStateTab = 'All';
export const NOTE_STATE_TABS: readonly NoteStateTab[] = ['Open', 'Done', 'All'];
export const NOTE_STATE_READ_OR_MOVED: NoteStateFilter = 'SteppedBack';
export const DEFAULT_NOTE_STATE: NoteStateTab = NOTE_STATE_OPEN;
export const NOTE_ACTION_DONE: NoteAction = 'done';
export const NOTE_ACTION_REOPEN: NoteAction = 'reopen';
export const NOTE_ACTION_KEEP_OPEN: NoteAction = 'keep-open';
export const BULK_DONE_STATE: BulkDoneState = 'Open';
export const RECEIVED_OLDER_THAN_DAYS = [1, 7, 30] as const;
export const NOTE_RETENTION_DAYS = 90;
export const LISTED_AT_UTC_ERROR_KEY = 'ListedAtUtc';
export const DIGEST_ERROR_KEY = 'Digest';
