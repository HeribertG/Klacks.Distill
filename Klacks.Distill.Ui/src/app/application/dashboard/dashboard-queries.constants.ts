// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DASHBOARD_COUNT_PAGE_SIZE, DASHBOARD_NOTE_PAGE_SIZE } from '../../domain/constants/dashboard.constants';
import { DEFAULT_NOTE_SORT, NEWEST_NOTE_SORT } from '../../domain/constants/note-filter.constants';
import { NOTE_STATE_ALL, NOTE_STATE_OPEN } from '../../domain/constants/note-state.constants';
import { FIRST_PAGE } from '../../domain/constants/paging.constants';
import { BulkListQuery } from '../../domain/models/messages/bulk-list-query.interface';
import { NoteListFilter } from '../../domain/models/notes/note-list-filter.interface';

export const NEWEST_NOTES_FILTER: NoteListFilter = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  olderThanDays: null,
  receivedBefore: null,
  state: NOTE_STATE_OPEN,
  readOrMoved: false,
  sort: NEWEST_NOTE_SORT,
  page: FIRST_PAGE,
  pageSize: DASHBOARD_NOTE_PAGE_SIZE,
};

export const WRITTEN_NOTES_FILTER: NoteListFilter = {
  ...NEWEST_NOTES_FILTER,
  state: NOTE_STATE_ALL,
};

export const DEADLINE_NOTES_FILTER: NoteListFilter = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: true,
  olderThanDays: null,
  receivedBefore: null,
  state: NOTE_STATE_OPEN,
  readOrMoved: false,
  sort: DEFAULT_NOTE_SORT,
  page: FIRST_PAGE,
  pageSize: DASHBOARD_NOTE_PAGE_SIZE,
};

export const WAITING_COUNT_QUERY: BulkListQuery = {
  waitingOnly: true,
  page: FIRST_PAGE,
  pageSize: DASHBOARD_COUNT_PAGE_SIZE,
};
